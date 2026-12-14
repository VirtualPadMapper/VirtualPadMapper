using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Threading;
using VirtualPadMapper.Native;
using VirtualPadMapper.Services;
using VirtualPadMapper.ViewModels;
using VirtualPadMapper.Views;

namespace VirtualPadMapper;

public partial class MainWindow : Window
{
    private const int DwmwaUseImmersiveDarkMode = 20;
    private const int DwmwaUseImmersiveDarkModeLegacy = 19;

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);
    private readonly MainViewModel _viewModel;
    private readonly TrayIconService _trayIcon;
    private readonly HudOverlayWindow _hudOverlay;
    private readonly RadialMenuWindow _radialMenu;
    private HwndSource? _hwndSource;
    private bool _isExiting;

    public MainWindow()
    {
        InitializeComponent();
        _viewModel = new MainViewModel();
        DataContext = _viewModel;

        _trayIcon = new TrayIconService();
        _hudOverlay = new HudOverlayWindow();
        _radialMenu = new RadialMenuWindow();

        ControllerDiagramControl.TargetClicked += target => _viewModel.BindTargetFromDiagram(target);
        _viewModel.BindingsChanged += () => ControllerDiagramControl.RefreshDiagram();
        _viewModel.OverlayConfigChanged += SyncTrayAndOverlay;
        _viewModel.ProfilesListChanged += () => _trayIcon.UpdateProfiles(_viewModel.Profiles, _viewModel.SelectedProfile);
        _viewModel.RadialMenuOpenRequested += () => _radialMenu.OpenAtCursor(_viewModel.RadialSlices.ToList());
        _viewModel.RadialMenuCloseRequested += () =>
        {
            var selected = _radialMenu.CloseAndGetSelection();
            if (selected is not null)
                _viewModel.TriggerRadialSlice(selected);
        };
        _viewModel.PreviewRadialMenuRequested += () =>
        {
            if (_radialMenu.IsVisible)
                _radialMenu.CloseAndGetSelection();
            else
                _radialMenu.OpenAtCursor(_viewModel.RadialSlices.ToList());
        };

        _trayIcon.ShowWindowRequested += RestoreFromTray;
        _trayIcon.ToggleRemappingRequested += () => Dispatcher.Invoke(_viewModel.ToggleRemapping);
        _trayIcon.ProfileSelectedRequested += profile => Dispatcher.Invoke(() => _viewModel.SelectedProfile = profile);
        _trayIcon.ExitRequested += () => Dispatcher.Invoke(() =>
        {
            _isExiting = true;
            Close();
        });

        _trayIcon.UpdateProfiles(_viewModel.Profiles, _viewModel.SelectedProfile);
        SyncTrayAndOverlay();

        _viewModel.PropertyChanged += OnViewModelPropertyChanged;
        LocationChanged += (_, _) => UpdateCaptureCancelButtonBounds();
        SizeChanged += (_, _) => UpdateCaptureCancelButtonBounds();
        UpdateWindowChromeState();
    }

    private void OnMinimizeWindowClick(object sender, RoutedEventArgs e) =>
        WindowState = WindowState.Minimized;

    private void OnMaximizeRestoreWindowClick(object sender, RoutedEventArgs e) =>
        WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;

    private void OnCloseWindowClick(object sender, RoutedEventArgs e) =>
        Close();

    private void UpdateWindowChromeState()
    {
        bool maximized = WindowState == WindowState.Maximized;
        RootWindowBorder.BorderThickness = new Thickness(maximized ? 0 : 1);
        RootLayoutGrid.Margin = new Thickness(maximized ? 7 : 0);
        MaximizeIcon.Visibility = maximized ? Visibility.Collapsed : Visibility.Visible;
        RestoreIcon.Visibility = maximized ? Visibility.Visible : Visibility.Collapsed;
        MaximizeRestoreButton.ToolTip = maximized ? "Restore" : "Maximize";
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(MainViewModel.IsCapturing))
            UpdateCaptureCancelButtonBounds();
    }

    private void UpdateCaptureCancelButtonBounds()
    {
        if (!_viewModel.IsCapturing)
        {
            _viewModel.ClearCaptureExcludeRect();
            return;
        }

        Dispatcher.BeginInvoke(DispatcherPriority.Loaded, () =>
        {
            if (!_viewModel.IsCapturing)
            {
                _viewModel.ClearCaptureExcludeRect();
                return;
            }

            try
            {
                if (CancelCaptureButton.IsVisible &&
                    CancelCaptureButton.ActualWidth > 0 &&
                    PresentationSource.FromVisual(CancelCaptureButton) is not null)
                {
                    var topLeft = CancelCaptureButton.PointToScreen(new System.Windows.Point(0, 0));
                    var bottomRight = CancelCaptureButton.PointToScreen(new System.Windows.Point(
                        CancelCaptureButton.ActualWidth,
                        CancelCaptureButton.ActualHeight));
                    _viewModel.SetCaptureExcludeRect(
                        (int)Math.Floor(topLeft.X),
                        (int)Math.Floor(topLeft.Y),
                        (int)Math.Ceiling(bottomRight.X),
                        (int)Math.Ceiling(bottomRight.Y));
                }
            }
            catch (InvalidOperationException)
            {
                // Ignore if window is closing or visual detached.
            }
        });
    }

    protected override void OnPreviewKeyDown(System.Windows.Input.KeyEventArgs e)
    {
        if (_viewModel.ShouldSwallowWpfKey)
        {
            e.Handled = true;
            if (_viewModel.IsBindingCaptureActive)
            {
                var key = e.Key == Key.System ? e.SystemKey : e.Key;
                int vk = KeyInterop.VirtualKeyFromKey(key);
                if (vk != 0)
                    _viewModel.TryCompleteCaptureFromWpfKey(vk);
            }
            return;
        }

        base.OnPreviewKeyDown(e);
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);

        var helper = new WindowInteropHelper(this);
        EnableDarkTitleBar(helper.Handle);
        _hwndSource = HwndSource.FromHwnd(helper.Handle);
        if (_hwndSource is not null)
        {
            _hwndSource.AddHook(WndProc);
            Win32Input.RegisterMouseRawInput(helper.Handle);
            Win32Input.RegisterKeyboardRawInput(helper.Handle);
            Win32Input.RegisterGamepadRawInput(helper.Handle);
        }
    }

    protected override void OnStateChanged(EventArgs e)
    {
        base.OnStateChanged(e);
        UpdateWindowChromeState();
        if (WindowState == WindowState.Minimized && _viewModel.MinimizeToTray && !_isExiting)
        {
            Hide();
            ShowInTaskbar = false;
        }
    }

    private void RestoreFromTray()
    {
        Dispatcher.Invoke(() =>
        {
            ShowInTaskbar = true;
            Show();
            WindowState = WindowState.Normal;
            Activate();
        });
    }

    private void SyncTrayAndOverlay()
    {
        _trayIcon.UpdateState(
            _viewModel.IsActive,
            _viewModel.IsPausedByFocus,
            _viewModel.SelectedControllerType,
            _viewModel.ProfileName);

        if (_viewModel.ShowHudOverlay && !_isExiting)
        {
            if (!_hudOverlay.IsVisible)
                _hudOverlay.Show();

            _hudOverlay.UpdateStatus(
                _viewModel.IsActive,
                _viewModel.IsPausedByFocus,
                _viewModel.SelectedControllerType,
                _viewModel.ProfileName,
                _viewModel.IsAdsActive,
                _viewModel.IsShiftLayerActive);
        }
        else if (_hudOverlay.IsVisible)
        {
            _hudOverlay.Hide();
        }
    }

    private static void EnableDarkTitleBar(IntPtr hwnd)
    {
        if (hwnd == IntPtr.Zero) return;
        try
        {
            int enabled = 1;
            if (DwmSetWindowAttribute(hwnd, DwmwaUseImmersiveDarkMode, ref enabled, sizeof(int)) != 0)
                _ = DwmSetWindowAttribute(hwnd, DwmwaUseImmersiveDarkModeLegacy, ref enabled, sizeof(int));
        }
        catch
        {
            // Ignore on older Windows versions without dark title bar DWM attribute support.
        }
    }

    private void OnNumericTextBoxKeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (e.Key == Key.Enter && sender is System.Windows.Controls.TextBox tb)
        {
            tb.GetBindingExpression(System.Windows.Controls.TextBox.TextProperty)?.UpdateSource();
            e.Handled = true;
        }
    }

    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == Win32Input.WM_INPUT)
        {
            _viewModel.ProcessRawInputMessage(lParam);
        }

        return IntPtr.Zero;
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        _isExiting = true;
        _viewModel.PropertyChanged -= OnViewModelPropertyChanged;
        _hwndSource?.RemoveHook(WndProc);
        _radialMenu.Close();
        _hudOverlay.Close();
        _trayIcon.Dispose();
        _viewModel.Dispose();
        base.OnClosing(e);
    }
}
