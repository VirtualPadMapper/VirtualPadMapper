using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using VirtualPadMapper.Models;
using VirtualPadMapper.Services;

namespace VirtualPadMapper.Controls;

public partial class AimTestPad : UserControl
{
    public static readonly DependencyProperty SettingsProperty = DependencyProperty.Register(
        nameof(Settings), typeof(MouseAimSettings), typeof(AimTestPad),
        new PropertyMetadata(new MouseAimSettings(), OnSettingsChanged));

    public static readonly DependencyProperty SettingsVersionProperty = DependencyProperty.Register(
        nameof(SettingsVersion), typeof(int), typeof(AimTestPad),
        new PropertyMetadata(0, OnSettingsChanged));

    private readonly MouseToStickMapper _testMapper = new();
    private readonly DispatcherTimer _tickTimer;
    private Point? _lastPos;
    private bool _isPointerInside;
    private bool _isAdsHeld;

    public AimTestPad()
    {
        InitializeComponent();
        _tickTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(16) };
        _tickTimer.Tick += OnPreviewTick;
        RedrawCurve();
    }

    public MouseAimSettings Settings
    {
        get => (MouseAimSettings)GetValue(SettingsProperty);
        set => SetValue(SettingsProperty, value);
    }

    public int SettingsVersion
    {
        get => (int)GetValue(SettingsVersionProperty);
        set => SetValue(SettingsVersionProperty, value);
    }

    private static void OnSettingsChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        var pad = (AimTestPad)d;
        pad.RedrawCurve();
    }

    public void RedrawCurve()
    {
        var s = Settings ?? new MouseAimSettings();
        PreviewStick.AntiDeadzone = s.AntiDeadzone;
        PreviewStick.DeadzoneShape = s.DeadzoneShape;

        CurveCanvas.Children.Clear();
        double w = CurveCanvas.Width;
        double h = CurveCanvas.Height;

        // Grid lines
        for (int i = 1; i <= 3; i++)
        {
            double gx = w * i / 4.0;
            double gy = h * i / 4.0;
            CurveCanvas.Children.Add(new Line { X1 = gx, Y1 = 0, X2 = gx, Y2 = h, Stroke = new SolidColorBrush(Color.FromRgb(0x1E, 0x1E, 0x24)), StrokeThickness = 1 });
            CurveCanvas.Children.Add(new Line { X1 = 0, Y1 = gy, X2 = w, Y2 = gy, Stroke = new SolidColorBrush(Color.FromRgb(0x1E, 0x1E, 0x24)), StrokeThickness = 1 });
        }

        // Anti-Deadzone floor shading
        double adz = Math.Clamp(s.AntiDeadzone, 0.0, 0.70);
        double adzHeight = adz * h;
        var band = new Rectangle
        {
            Width = w,
            Height = adzHeight,
            Fill = new SolidColorBrush(Color.FromArgb(0x26, 0xF5, 0x9E, 0x0B))
        };
        Canvas.SetLeft(band, 0);
        Canvas.SetTop(band, h - adzHeight);
        CurveCanvas.Children.Add(band);

        // Linear reference diagonal
        CurveCanvas.Children.Add(new Line
        {
            X1 = 0, Y1 = h, X2 = w, Y2 = 0,
            Stroke = new SolidColorBrush(Color.FromRgb(0x3F, 0x3F, 0x4A)),
            StrokeDashArray = new DoubleCollection { 3, 3 },
            StrokeThickness = 1
        });

        // Response curve polyline
        double curve = Math.Clamp(s.ResponseCurve, 0.25, 3.0);
        var polyline = new Polyline
        {
            Stroke = new SolidColorBrush(Color.FromRgb(0xF5, 0x9E, 0x0B)),
            StrokeThickness = 2.2
        };

        const int steps = 40;
        for (int i = 0; i <= steps; i++)
        {
            double xNorm = (double)i / steps;
            double yNorm = xNorm < 1e-6 ? 0.0 : Math.Clamp(adz + Math.Pow(xNorm, curve) * (1.0 - adz), 0.0, 1.0);
            polyline.Points.Add(new Point(xNorm * w, h - yNorm * h));
        }
        CurveCanvas.Children.Add(polyline);

        CurveLegendText.Text = $"Floor: {Math.Round(adz * 100)}% • Curve: {curve:F2} • ADS: {(s.AdsSensitivityEnabled ? $"{s.AdsSensitivityMultiplier:F2}x" : "Off")}";
    }

    private void OnTestSurfaceMouseMove(object sender, MouseEventArgs e)
    {
        Point pos = e.GetPosition(TestSurface);
        if (!_isPointerInside)
        {
            _isPointerInside = true;
            _lastPos = pos;
            _tickTimer.Start();
            return;
        }

        if (_lastPos is Point prev)
        {
            int dx = (int)Math.Round(pos.X - prev.X);
            int dy = (int)Math.Round(pos.Y - prev.Y);
            _testMapper.AddRawDelta(dx, dy);
        }
        _lastPos = pos;
        _isAdsHeld = e.RightButton == MouseButtonState.Pressed;
    }

    private void OnTestSurfaceMouseButton(object sender, MouseButtonEventArgs e)
    {
        _isAdsHeld = e.RightButton == MouseButtonState.Pressed;
    }

    private void OnTestSurfaceMouseLeave(object sender, MouseEventArgs e)
    {
        _isPointerInside = false;
        _isAdsHeld = false;
        _lastPos = null;
        _testMapper.Reset();
        PreviewStick.StickX = 0;
        PreviewStick.StickY = 0;
        TestStatusText.Text = "Idle";
        _tickTimer.Stop();
    }

    private void OnPreviewTick(object? sender, EventArgs e)
    {
        var s = Settings ?? new MouseAimSettings();
        var (sx, sy) = _testMapper.ComputeStick(s, _isAdsHeld);
        PreviewStick.StickX = sx;
        PreviewStick.StickY = sy;
        TestStatusText.Text = _isAdsHeld && s.AdsSensitivityEnabled
            ? $"ADS ({s.AdsSensitivityMultiplier:F2}x)"
            : "Hipfire (1.00x)";
    }
}
