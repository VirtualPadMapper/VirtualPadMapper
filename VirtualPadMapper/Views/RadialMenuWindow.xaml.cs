using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using VirtualPadMapper.Models;
using VirtualPadMapper.Native;
using VirtualPadMapper.Services;

namespace VirtualPadMapper.Views;

public partial class RadialMenuWindow : Window
{
    private readonly DispatcherTimer _trackTimer;
    private IReadOnlyList<RadialSlice> _slices = [];
    private readonly List<Border> _sliceBadges = [];
    private Point _centerScreenPx;
    private int _selectedIndex = -1;

    public RadialMenuWindow()
    {
        InitializeComponent();
        _trackTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(16) };
        _trackTimer.Tick += OnTrackTick;
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        var hwnd = new WindowInteropHelper(this).Handle;
        Win32Input.MakeWindowClickThrough(hwnd);
    }

    public void OpenAtCursor(IReadOnlyList<RadialSlice> slices)
    {
        _slices = slices;
        _selectedIndex = -1;
        CenterSelectionText.Text = "Select";

        var (cx, cy) = Win32SendInput.GetCursorPosition();
        _centerScreenPx = new Point(cx, cy);

        var source = PresentationSource.FromVisual(this);
        double dpiX = source?.CompositionTarget?.TransformToDevice.M11 ?? 1.0;
        double dpiY = source?.CompositionTarget?.TransformToDevice.M22 ?? 1.0;

        Left = (cx / dpiX) - Width / 2.0;
        Top = (cy / dpiY) - Height / 2.0;

        RebuildWheel();
        if (!IsVisible)
            Show();
        _trackTimer.Start();
    }

    public RadialSlice? CloseAndGetSelection()
    {
        _trackTimer.Stop();
        if (IsVisible)
            Hide();

        if (_selectedIndex >= 0 && _selectedIndex < _slices.Count)
            return _slices[_selectedIndex];

        return null;
    }

    private void RebuildWheel()
    {
        WheelCanvas.Children.Clear();
        _sliceBadges.Clear();

        if (_slices.Count == 0)
            return;

        const double cx = 145.0;
        const double cy = 145.0;
        const double innerR = 32.0;
        const double outerR = 134.0;
        const double labelR = 92.0;

        double stepRad = (2.0 * Math.PI) / _slices.Count;

        for (int i = 0; i < _slices.Count; i++)
        {
            double dividerAngle = -Math.PI / 2.0 + (i - 0.5) * stepRad;
            WheelCanvas.Children.Add(new Line
            {
                X1 = cx + Math.Cos(dividerAngle) * innerR,
                Y1 = cy + Math.Sin(dividerAngle) * innerR,
                X2 = cx + Math.Cos(dividerAngle) * outerR,
                Y2 = cy + Math.Sin(dividerAngle) * outerR,
                Stroke = new SolidColorBrush(Color.FromRgb(0x2A, 0x2A, 0x33)),
                StrokeThickness = 1.2
            });

            double midAngle = -Math.PI / 2.0 + i * stepRad;
            double lx = cx + Math.Cos(midAngle) * labelR;
            double ly = cy + Math.Sin(midAngle) * labelR;

            var badge = new Border
            {
                Background = new SolidColorBrush(Color.FromRgb(0x1E, 0x1E, 0x24)),
                BorderBrush = new SolidColorBrush(Color.FromRgb(0x34, 0x34, 0x3E)),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(6),
                Padding = new Thickness(7, 3.5, 7, 3.5),
                Child = new TextBlock
                {
                    Text = _slices[i].Label,
                    Foreground = new SolidColorBrush(Color.FromRgb(0xF4, 0xF4, 0xF6)),
                    FontSize = 10,
                    FontWeight = FontWeights.SemiBold,
                    MaxWidth = 74,
                    TextTrimming = TextTrimming.CharacterEllipsis
                }
            };

            badge.Measure(new Size(120, 40));
            Canvas.SetLeft(badge, lx - badge.DesiredSize.Width / 2.0);
            Canvas.SetTop(badge, ly - badge.DesiredSize.Height / 2.0);
            WheelCanvas.Children.Add(badge);
            _sliceBadges.Add(badge);
        }
    }

    private void OnTrackTick(object? sender, EventArgs e)
    {
        var (mx, my) = Win32SendInput.GetCursorPosition();
        double dx = mx - _centerScreenPx.X;
        double dy = my - _centerScreenPx.Y;

        int next = RadialSectorCalculator.GetSelectedSector(dx, dy, centerDeadzoneRadius: 24.0, _slices.Count);
        if (next == _selectedIndex)
            return;

        _selectedIndex = next;
        for (int i = 0; i < _sliceBadges.Count; i++)
        {
            bool selected = i == _selectedIndex;
            _sliceBadges[i].Background = new SolidColorBrush(selected
                ? Color.FromRgb(0x2B, 0x21, 0x10)
                : Color.FromRgb(0x1E, 0x1E, 0x24));
            _sliceBadges[i].BorderBrush = new SolidColorBrush(selected
                ? Color.FromRgb(0xF5, 0x9E, 0x0B)
                : Color.FromRgb(0x34, 0x34, 0x3E));
        }

        CenterSelectionText.Text = _selectedIndex >= 0 ? _slices[_selectedIndex].Label : "Select";
    }
}
