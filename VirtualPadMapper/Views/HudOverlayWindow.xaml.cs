using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using VirtualPadMapper.Models;
using VirtualPadMapper.Native;

namespace VirtualPadMapper.Views;

public partial class HudOverlayWindow : Window
{
    public HudOverlayWindow()
    {
        InitializeComponent();
        Loaded += (_, _) => PositionTopRight();
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        var hwnd = new WindowInteropHelper(this).Handle;
        Win32Input.MakeWindowClickThrough(hwnd);
    }

    public void UpdateStatus(
        bool isActive,
        bool isPausedByFocus,
        ControllerType controllerType,
        string profileName,
        bool isAds,
        bool isShift)
    {
        string padLabel = ControllerTypeLabels.GetLabel(controllerType);

        if (!isActive)
        {
            StatusDot.Fill = new SolidColorBrush(Color.FromRgb(0x64, 0x74, 0x8B));
            StatusTitle.Text = $"VirtualPadMapper: OFF ({profileName})";
        }
        else if (isPausedByFocus)
        {
            StatusDot.Fill = new SolidColorBrush(Color.FromRgb(0xF5, 0x9E, 0x0B));
            StatusTitle.Text = $"VirtualPadMapper: PAUSED ({padLabel})";
        }
        else
        {
            StatusDot.Fill = new SolidColorBrush(Color.FromRgb(0x22, 0xC5, 0x5E));
            StatusTitle.Text = $"VirtualPadMapper: ACTIVE [{padLabel}]";
        }

        var tags = new List<string>(2);
        if (isActive && !isPausedByFocus)
        {
            if (isAds) tags.Add("[ADS]");
            if (isShift) tags.Add("[SHIFT]");
        }

        if (tags.Count > 0)
        {
            ModifiersText.Text = string.Join(" ", tags);
            ModifiersText.Visibility = Visibility.Visible;
        }
        else
        {
            ModifiersText.Visibility = Visibility.Collapsed;
        }

        PositionTopRight();
    }

    private void PositionTopRight()
    {
        var workArea = SystemParameters.WorkArea;
        Left = workArea.Right - ActualWidth - 14;
        Top = workArea.Top + 14;
    }
}
