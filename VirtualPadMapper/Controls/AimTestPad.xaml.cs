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

    public static readonly DependencyProperty AntiDeadzoneProperty = DependencyProperty.Register(
        nameof(AntiDeadzone), typeof(double), typeof(AimTestPad),
        new FrameworkPropertyMetadata(0.18, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault, OnSettingsChanged));

    public static readonly DependencyProperty ResponseCurveProperty = DependencyProperty.Register(
        nameof(ResponseCurve), typeof(double), typeof(AimTestPad),
        new FrameworkPropertyMetadata(1.0, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault, OnSettingsChanged));

    private enum CurveDragTarget
    {
        None,
        AntiDeadzoneFloor,
        ResponseCurveMidpoint
    }

    private readonly MouseToStickMapper _testMapper = new();
    private readonly DispatcherTimer _tickTimer;
    private Point? _lastPos;
    private bool _isPointerInside;
    private bool _isAdsHeld;
    private CurveDragTarget _dragTarget = CurveDragTarget.None;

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

    public double AntiDeadzone
    {
        get => (double)GetValue(AntiDeadzoneProperty);
        set => SetValue(AntiDeadzoneProperty, value);
    }

    public double ResponseCurve
    {
        get => (double)GetValue(ResponseCurveProperty);
        set => SetValue(ResponseCurveProperty, value);
    }

    public static double ComputeAntiDeadzoneFromCanvasY(double y, double canvasHeight)
    {
        if (canvasHeight <= 0) return 0.0;
        double yNorm = 1.0 - (y / canvasHeight);
        return Math.Round(Math.Clamp(yNorm, 0.0, 0.50), 2);
    }

    public static double ComputeResponseCurveFromCanvasPoint(double y, double canvasHeight, double antiDeadzone)
    {
        if (canvasHeight <= 0) return 1.0;
        double yNorm = Math.Clamp(1.0 - (y / canvasHeight), 0.0, 1.0);
        double adz = Math.Clamp(antiDeadzone, 0.0, 0.50);
        double span = Math.Max(0.05, 1.0 - adz);
        double t = Math.Clamp((yNorm - adz) / span, 0.05, 0.95);
        double curve = Math.Log(t) / Math.Log(0.5);
        return Math.Round(Math.Clamp(curve, 0.50, 2.50), 2);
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

        if (_dragTarget == CurveDragTarget.ResponseCurveMidpoint)
        {
            CurveCanvas.Children.Add(new Line
            {
                X1 = w * 0.5, Y1 = 0, X2 = w * 0.5, Y2 = h,
                Stroke = new SolidColorBrush(Color.FromArgb(0x55, 0xFB, 0xBF, 0x24)),
                StrokeDashArray = new DoubleCollection { 2, 2 },
                StrokeThickness = 1
            });
        }

        // Draggable Anti-Deadzone floor handle (left edge)
        double floorY = Math.Clamp(h - adz * h, 6, h - 6);
        bool floorDragging = _dragTarget == CurveDragTarget.AntiDeadzoneFloor;
        var floorHandle = new Ellipse
        {
            Width = floorDragging ? 13 : 11,
            Height = floorDragging ? 13 : 11,
            Fill = new SolidColorBrush(floorDragging ? Color.FromRgb(0xFB, 0xBF, 0x24) : Color.FromRgb(0x16, 0x16, 0x1A)),
            Stroke = new SolidColorBrush(Color.FromRgb(0xF5, 0x9E, 0x0B)),
            StrokeThickness = 2
        };
        Canvas.SetLeft(floorHandle, 8 - floorHandle.Width / 2.0);
        Canvas.SetTop(floorHandle, floorY - floorHandle.Height / 2.0);
        CurveCanvas.Children.Add(floorHandle);

        // Draggable Response Curve midpoint handle (center X = 0.5)
        double midYNorm = Math.Clamp(adz + Math.Pow(0.5, curve) * (1.0 - adz), 0.0, 1.0);
        double midX = w * 0.5;
        double midY = Math.Clamp(h - midYNorm * h, 6, h - 6);
        bool curveDragging = _dragTarget == CurveDragTarget.ResponseCurveMidpoint;
        var curveHandle = new Ellipse
        {
            Width = curveDragging ? 14 : 12,
            Height = curveDragging ? 14 : 12,
            Fill = new SolidColorBrush(curveDragging ? Color.FromRgb(0xFB, 0xBF, 0x24) : Color.FromRgb(0xF5, 0x9E, 0x0B)),
            Stroke = new SolidColorBrush(Color.FromRgb(0xF4, 0xF4, 0xF6)),
            StrokeThickness = 1.6
        };
        Canvas.SetLeft(curveHandle, midX - curveHandle.Width / 2.0);
        Canvas.SetTop(curveHandle, midY - curveHandle.Height / 2.0);
        CurveCanvas.Children.Add(curveHandle);

        CurveLegendText.Text = $"Floor: {Math.Round(adz * 100)}% • Curve: {curve:F2} • ADS: {(s.AdsSensitivityEnabled ? $"{s.AdsSensitivityMultiplier:F2}x" : "Off")}";
    }

    private void OnCurveMouseDown(object sender, MouseButtonEventArgs e)
    {
        Point pos = e.GetPosition(CurveCanvas);
        double w = CurveCanvas.Width;
        double h = CurveCanvas.Height;
        double adz = Math.Clamp((Settings ?? new MouseAimSettings()).AntiDeadzone, 0.0, 0.50);
        double floorY = h - adz * h;

        double distToFloor = Math.Sqrt(Math.Pow(pos.X - 8, 2) + Math.Pow(pos.Y - floorY, 2));
        _dragTarget = (distToFloor <= 22 || pos.X < w * 0.22)
            ? CurveDragTarget.AntiDeadzoneFloor
            : CurveDragTarget.ResponseCurveMidpoint;

        CurveCanvas.CaptureMouse();
        ApplyCurveDrag(pos);
        e.Handled = true;
    }

    private void OnCurveMouseMove(object sender, MouseEventArgs e)
    {
        if (_dragTarget == CurveDragTarget.None || e.LeftButton != MouseButtonState.Pressed)
            return;

        ApplyCurveDrag(e.GetPosition(CurveCanvas));
    }

    private void OnCurveMouseUp(object sender, MouseButtonEventArgs e)
    {
        EndCurveDrag();
    }

    private void OnCurveMouseLeave(object sender, MouseEventArgs e)
    {
        if (!CurveCanvas.IsMouseCaptured)
            EndCurveDrag();
    }

    private void EndCurveDrag()
    {
        if (_dragTarget == CurveDragTarget.None)
            return;

        _dragTarget = CurveDragTarget.None;
        if (CurveCanvas.IsMouseCaptured)
            CurveCanvas.ReleaseMouseCapture();
        RedrawCurve();
    }

    private void ApplyCurveDrag(Point pos)
    {
        double h = CurveCanvas.Height;
        if (_dragTarget == CurveDragTarget.AntiDeadzoneFloor)
        {
            double nextAdz = ComputeAntiDeadzoneFromCanvasY(pos.Y, h);
            if (Math.Abs(AntiDeadzone - nextAdz) > 0.001)
                AntiDeadzone = nextAdz;
            else
                RedrawCurve();
        }
        else if (_dragTarget == CurveDragTarget.ResponseCurveMidpoint)
        {
            double adz = Math.Clamp((Settings ?? new MouseAimSettings()).AntiDeadzone, 0.0, 0.50);
            double nextCurve = ComputeResponseCurveFromCanvasPoint(pos.Y, h, adz);
            if (Math.Abs(ResponseCurve - nextCurve) > 0.001)
                ResponseCurve = nextCurve;
            else
                RedrawCurve();
        }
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
