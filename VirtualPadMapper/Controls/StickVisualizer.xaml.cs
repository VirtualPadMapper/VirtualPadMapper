using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using VirtualPadMapper.Models;

namespace VirtualPadMapper.Controls;

public partial class StickVisualizer : UserControl
{
    public static readonly DependencyProperty TitleProperty = DependencyProperty.Register(
        nameof(Title), typeof(string), typeof(StickVisualizer),
        new PropertyMetadata("STICK", (d, e) => ((StickVisualizer)d).TitleText.Text = e.NewValue?.ToString() ?? ""));

    public static readonly DependencyProperty StickXProperty = DependencyProperty.Register(
        nameof(StickX), typeof(double), typeof(StickVisualizer),
        new PropertyMetadata(0.0, OnVisualChanged));

    public static readonly DependencyProperty StickYProperty = DependencyProperty.Register(
        nameof(StickY), typeof(double), typeof(StickVisualizer),
        new PropertyMetadata(0.0, OnVisualChanged));

    public static readonly DependencyProperty AntiDeadzoneProperty = DependencyProperty.Register(
        nameof(AntiDeadzone), typeof(double), typeof(StickVisualizer),
        new PropertyMetadata(0.0, OnVisualChanged));

    public static readonly DependencyProperty DeadzoneShapeProperty = DependencyProperty.Register(
        nameof(DeadzoneShape), typeof(DeadzoneShape), typeof(StickVisualizer),
        new PropertyMetadata(DeadzoneShape.Circular, OnVisualChanged));

    public static readonly DependencyProperty AccentBrushProperty = DependencyProperty.Register(
        nameof(AccentBrush), typeof(Brush), typeof(StickVisualizer),
        new PropertyMetadata(new SolidColorBrush(Color.FromRgb(0x22, 0xC5, 0x5E)), OnVisualChanged));

    public StickVisualizer()
    {
        InitializeComponent();
        UpdateVisuals();
    }

    public string Title
    {
        get => (string)GetValue(TitleProperty);
        set => SetValue(TitleProperty, value);
    }

    public double StickX
    {
        get => (double)GetValue(StickXProperty);
        set => SetValue(StickXProperty, value);
    }

    public double StickY
    {
        get => (double)GetValue(StickYProperty);
        set => SetValue(StickYProperty, value);
    }

    public double AntiDeadzone
    {
        get => (double)GetValue(AntiDeadzoneProperty);
        set => SetValue(AntiDeadzoneProperty, value);
    }

    public DeadzoneShape DeadzoneShape
    {
        get => (DeadzoneShape)GetValue(DeadzoneShapeProperty);
        set => SetValue(DeadzoneShapeProperty, value);
    }

    public Brush AccentBrush
    {
        get => (Brush)GetValue(AccentBrushProperty);
        set => SetValue(AccentBrushProperty, value);
    }

    private static void OnVisualChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        ((StickVisualizer)d).UpdateVisuals();
    }

    private void UpdateVisuals()
    {
        const double center = 63.0;
        const double radius = 53.0;

        double x = Math.Clamp(StickX, -1.0, 1.0);
        double y = Math.Clamp(StickY, -1.0, 1.0);

        // +Y is Up on gamepad stick, while Canvas.Top increases downward.
        double px = center + x * radius;
        double py = center - y * radius;

        StickVectorLine.X1 = center;
        StickVectorLine.Y1 = center;
        StickVectorLine.X2 = px;
        StickVectorLine.Y2 = py;
        StickVectorLine.Stroke = AccentBrush;

        Canvas.SetLeft(StickDot, px - StickDot.Width / 2.0);
        Canvas.SetTop(StickDot, py - StickDot.Height / 2.0);
        StickDot.Fill = AccentBrush;

        double dzDiameter = Math.Clamp(AntiDeadzone, 0.0, 0.7) * radius * 2.0;
        bool showDz = dzDiameter > 1.0;

        CircularDeadzoneShape.Width = dzDiameter;
        CircularDeadzoneShape.Height = dzDiameter;
        AxialDeadzoneShape.Width = dzDiameter;
        AxialDeadzoneShape.Height = dzDiameter;

        CircularDeadzoneShape.Visibility = showDz && DeadzoneShape == DeadzoneShape.Circular
            ? Visibility.Visible
            : Visibility.Collapsed;
        AxialDeadzoneShape.Visibility = showDz && DeadzoneShape == DeadzoneShape.Axial
            ? Visibility.Visible
            : Visibility.Collapsed;

        CoordsText.Text = $"X: {x:+0.00;-0.00;0.00}  Y: {y:+0.00;-0.00;0.00}";
    }
}
