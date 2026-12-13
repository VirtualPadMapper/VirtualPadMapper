using System.ComponentModel;
using System.Windows;
using System.Windows.Interop;
using VirtualPadMapper.Native;
using VirtualPadMapper.ViewModels;

namespace VirtualPadMapper;

public partial class MainWindow : Window
{
    private readonly MainViewModel _viewModel;
    private HwndSource? _hwndSource;

    public MainWindow()
    {
        InitializeComponent();
        _viewModel = new MainViewModel();
        DataContext = _viewModel;
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);

        var helper = new WindowInteropHelper(this);
        _hwndSource = HwndSource.FromHwnd(helper.Handle);
        if (_hwndSource is not null)
        {
            _hwndSource.AddHook(WndProc);
            Win32Input.RegisterMouseRawInput(helper.Handle);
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
        _hwndSource?.RemoveHook(WndProc);
        _viewModel.Dispose();
        base.OnClosing(e);
    }
}
