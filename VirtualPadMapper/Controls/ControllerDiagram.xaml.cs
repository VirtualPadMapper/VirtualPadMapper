using System.Collections.Specialized;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using VirtualPadMapper.Models;
using VirtualPadMapper.ViewModels;

namespace VirtualPadMapper.Controls;

public partial class ControllerDiagram : UserControl
{
    public static readonly DependencyProperty ControllerTypeProperty = DependencyProperty.Register(
        nameof(ControllerType), typeof(ControllerType), typeof(ControllerDiagram),
        new PropertyMetadata(ControllerType.Xbox360, OnStateChanged));

    public static readonly DependencyProperty MappingsProperty = DependencyProperty.Register(
        nameof(Mappings), typeof(IEnumerable<MappingRowViewModel>), typeof(ControllerDiagram),
        new PropertyMetadata(null, OnMappingsChanged));

    public static readonly DependencyProperty ActiveTargetsProperty = DependencyProperty.Register(
        nameof(ActiveTargets), typeof(IReadOnlyCollection<GamepadTarget>), typeof(ControllerDiagram),
        new PropertyMetadata(Array.Empty<GamepadTarget>(), OnStateChanged));

    public static readonly DependencyProperty CapturingTargetProperty = DependencyProperty.Register(
        nameof(CapturingTarget), typeof(GamepadTarget?), typeof(ControllerDiagram),
        new PropertyMetadata(null, OnStateChanged));

    public event Action<GamepadTarget>? TargetClicked;

    private readonly Dictionary<GamepadTarget, Button> _buttons;
    private INotifyCollectionChanged? _subscribedCollection;

    public ControllerDiagram()
    {
        InitializeComponent();
        _buttons = new Dictionary<GamepadTarget, Button>
        {
            [GamepadTarget.LeftTrigger] = BtnLT,
            [GamepadTarget.RightTrigger] = BtnRT,
            [GamepadTarget.LeftBumper] = BtnLB,
            [GamepadTarget.RightBumper] = BtnRB,
            [GamepadTarget.Back] = BtnBack,
            [GamepadTarget.Start] = BtnStart,
            [GamepadTarget.Guide] = BtnGuide,
            [GamepadTarget.TouchpadClick] = BtnTouchpad,
            [GamepadTarget.DPadUp] = BtnDPadUp,
            [GamepadTarget.DPadDown] = BtnDPadDown,
            [GamepadTarget.DPadLeft] = BtnDPadLeft,
            [GamepadTarget.DPadRight] = BtnDPadRight,
            [GamepadTarget.A] = BtnA,
            [GamepadTarget.B] = BtnB,
            [GamepadTarget.X] = BtnX,
            [GamepadTarget.Y] = BtnY,
            [GamepadTarget.LeftStickClick] = BtnLS,
            [GamepadTarget.RightStickClick] = BtnRS,
            [GamepadTarget.LeftStickUp] = BtnLsUp,
            [GamepadTarget.LeftStickDown] = BtnLsDown,
            [GamepadTarget.LeftStickLeft] = BtnLsLeft,
            [GamepadTarget.LeftStickRight] = BtnLsRight
        };

        RefreshDiagram();
    }

    public ControllerType ControllerType
    {
        get => (ControllerType)GetValue(ControllerTypeProperty);
        set => SetValue(ControllerTypeProperty, value);
    }

    public IEnumerable<MappingRowViewModel>? Mappings
    {
        get => (IEnumerable<MappingRowViewModel>?)GetValue(MappingsProperty);
        set => SetValue(MappingsProperty, value);
    }

    public IReadOnlyCollection<GamepadTarget> ActiveTargets
    {
        get => (IReadOnlyCollection<GamepadTarget>)GetValue(ActiveTargetsProperty);
        set => SetValue(ActiveTargetsProperty, value);
    }

    public GamepadTarget? CapturingTarget
    {
        get => (GamepadTarget?)GetValue(CapturingTargetProperty);
        set => SetValue(CapturingTargetProperty, value);
    }

    private static void OnStateChanged(DependencyObject d, DependencyPropertyChangedEventArgs e) =>
        ((ControllerDiagram)d).RefreshDiagram();

    private static void OnMappingsChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        var diagram = (ControllerDiagram)d;
        if (diagram._subscribedCollection is not null)
            diagram._subscribedCollection.CollectionChanged -= diagram.OnCollectionChanged;

        if (e.NewValue is INotifyCollectionChanged notify)
        {
            diagram._subscribedCollection = notify;
            notify.CollectionChanged += diagram.OnCollectionChanged;
        }
        else
        {
            diagram._subscribedCollection = null;
        }

        diagram.RefreshDiagram();
    }

    private void OnCollectionChanged(object? sender, NotifyCollectionChangedEventArgs e) => RefreshDiagram();

    public void RefreshDiagram()
    {
        bool isPs = ControllerType == ControllerType.DualShock4;
        LayoutTitleText.Text = isPs ? "DUALSHOCK LAYOUT (SYMMETRIC STICKS)" : "XBOX LAYOUT (ASYMMETRIC STICKS)";
        LayoutTitleText.Foreground = new SolidColorBrush(isPs
            ? Color.FromRgb(0x60, 0xA5, 0xFA)
            : Color.FromRgb(0x10, 0xB9, 0x81));

        ApplyPhysicalLayout(isPs);

        var boundLookup = new Dictionary<GamepadTarget, List<string>>();
        if (Mappings is not null)
        {
            foreach (var row in Mappings)
            {
                if (!boundLookup.TryGetValue(row.Target, out var list))
                {
                    list = [];
                    boundLookup[row.Target] = list;
                }
                string label = row.ShiftLayerOnly ? $"[S] {row.InputDisplayName}" : row.InputDisplayName;
                list.Add(label);
            }
        }

        var activeSet = ActiveTargets is { Count: > 0 }
            ? new HashSet<GamepadTarget>(ActiveTargets)
            : null;

        var activeBg = new SolidColorBrush(isPs ? Color.FromRgb(0x1E, 0x3A, 0x8A) : Color.FromRgb(0x06, 0x5F, 0x46));
        var activeBorder = new SolidColorBrush(isPs ? Color.FromRgb(0x3B, 0x82, 0xF6) : Color.FromRgb(0x10, 0xB9, 0x81));
        var listeningBg = new SolidColorBrush(Color.FromRgb(0x2B, 0x21, 0x10));
        var listeningBorder = new SolidColorBrush(Color.FromRgb(0xF5, 0x9E, 0x0B));
        var normalBg = new SolidColorBrush(Color.FromRgb(0x1E, 0x1E, 0x24));
        var normalBorder = new SolidColorBrush(Color.FromRgb(0x32, 0x32, 0x3C));

        foreach (var (target, btn) in _buttons)
        {
            bool isListening = CapturingTarget == target;
            string shortLabel = GetCompactTargetName(target, ControllerType);
            string boundText = isListening
                ? "..."
                : (boundLookup.TryGetValue(target, out var keys)
                    ? string.Join(", ", keys.Take(2))
                    : "—");

            string fullBoundText = isListening
                ? "Listening for input..."
                : (boundLookup.TryGetValue(target, out var allKeys)
                    ? string.Join(", ", allKeys)
                    : "Unbound");
            btn.ToolTip = $"{GamepadTargetLabels.GetLabel(target, ControllerType)}: {fullBoundText}";

            double maxLabelWidth = double.IsNaN(btn.Width) ? 90 : Math.Max(34, btn.Width - 10);
            var stack = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center };
            stack.Children.Add(new TextBlock
            {
                Text = shortLabel,
                FontSize = 10.5,
                FontWeight = FontWeights.SemiBold,
                Foreground = new SolidColorBrush(Color.FromRgb(0xF4, 0xF4, 0xF6)),
                HorizontalAlignment = HorizontalAlignment.Center
            });
            stack.Children.Add(new TextBlock
            {
                Text = boundText,
                FontSize = 9,
                FontFamily = new FontFamily("Cascadia Mono, Consolas"),
                Foreground = isListening
                    ? new SolidColorBrush(Color.FromRgb(0xFB, 0xBF, 0x24))
                    : (boundLookup.ContainsKey(target)
                        ? new SolidColorBrush(Color.FromRgb(0xF5, 0x9E, 0x0B))
                        : new SolidColorBrush(Color.FromRgb(0x52, 0x52, 0x5B))),
                HorizontalAlignment = HorizontalAlignment.Center,
                TextTrimming = TextTrimming.CharacterEllipsis,
                MaxWidth = maxLabelWidth
            });

            btn.Content = stack;

            bool isPressed = activeSet is not null && activeSet.Contains(target);
            btn.Background = isListening ? listeningBg : (isPressed ? activeBg : normalBg);
            btn.BorderBrush = isListening
                ? listeningBorder
                : (isPressed ? activeBorder : GetIdleBorderBrush(target, isPs, normalBorder));
        }
    }

    private void ApplyPhysicalLayout(bool isPs)
    {
        if (!isPs)
        {
            // Xbox: asymmetric Left Stick (upper-left) & D-Pad (lower-left)
            SetElementBounds(LeftStickHousing, 147, 122, 102, 102);
            SetElementBounds(BtnLS, 168, 143, 60, 60);
            SetElementBounds(BtnLsUp, 174, 102, 48, 34);
            SetElementBounds(BtnLsDown, 174, 210, 48, 34);
            SetElementBounds(BtnLsLeft, 114, 156, 48, 34);
            SetElementBounds(BtnLsRight, 234, 156, 48, 34);

            SetElementBounds(DPadCenterHub, 258, 286, 40, 32);
            SetElementBounds(BtnDPadUp, 256, 248, 44, 36);
            SetElementBounds(BtnDPadDown, 256, 320, 44, 36);
            SetElementBounds(BtnDPadLeft, 214, 284, 44, 36);
            SetElementBounds(BtnDPadRight, 298, 284, 44, 36);

            BtnTouchpad.Visibility = Visibility.Collapsed;
            SetElementBounds(BtnGuide, 351, 98, 58, 58);
            SetElementBounds(BtnBack, 298, 170, 74, 36);
            SetElementBounds(BtnStart, 388, 170, 74, 36);

            SetElementBounds(RightStickHousing, 436, 250, 96, 96);
            SetElementBounds(BtnRS, 452, 266, 64, 64);
        }
        else
        {
            // DualShock: D-Pad upper-left, Touchpad top-center, symmetric Left & Right Sticks below
            SetElementBounds(DPadCenterHub, 174, 158, 40, 32);
            SetElementBounds(BtnDPadUp, 172, 120, 44, 36);
            SetElementBounds(BtnDPadDown, 172, 192, 44, 36);
            SetElementBounds(BtnDPadLeft, 130, 156, 44, 36);
            SetElementBounds(BtnDPadRight, 214, 156, 44, 36);

            BtnTouchpad.Visibility = Visibility.Visible;
            SetElementBounds(BtnTouchpad, 304, 92, 152, 64);
            SetElementBounds(BtnBack, 238, 100, 58, 36);
            SetElementBounds(BtnStart, 464, 100, 58, 36);

            SetElementBounds(LeftStickHousing, 220, 244, 102, 102);
            SetElementBounds(BtnLS, 241, 265, 60, 60);
            SetElementBounds(BtnLsUp, 247, 226, 48, 32);
            SetElementBounds(BtnLsDown, 247, 332, 48, 30);
            SetElementBounds(BtnLsLeft, 188, 280, 46, 30);
            SetElementBounds(BtnLsRight, 304, 280, 46, 30);

            SetElementBounds(BtnGuide, 354, 272, 52, 52);

            SetElementBounds(RightStickHousing, 442, 247, 96, 96);
            SetElementBounds(BtnRS, 458, 263, 64, 64);
        }
    }

    private static void SetElementBounds(FrameworkElement element, double left, double top, double width, double height)
    {
        Canvas.SetLeft(element, left);
        Canvas.SetTop(element, top);
        element.Width = width;
        element.Height = height;
    }

    private static SolidColorBrush GetIdleBorderBrush(GamepadTarget target, bool isPs, SolidColorBrush fallback)
    {
        if (isPs)
        {
            return target switch
            {
                GamepadTarget.A => new SolidColorBrush(Color.FromRgb(0x27, 0x3C, 0x6B)), // Cross blue
                GamepadTarget.B => new SolidColorBrush(Color.FromRgb(0x63, 0x26, 0x2D)), // Circle red
                GamepadTarget.X => new SolidColorBrush(Color.FromRgb(0x5E, 0x2B, 0x4E)), // Square pink
                GamepadTarget.Y => new SolidColorBrush(Color.FromRgb(0x1E, 0x4D, 0x3B)), // Triangle green
                _ => fallback
            };
        }

        return target switch
        {
            GamepadTarget.A => new SolidColorBrush(Color.FromRgb(0x1E, 0x4D, 0x3B)), // Green
            GamepadTarget.B => new SolidColorBrush(Color.FromRgb(0x5C, 0x23, 0x27)), // Red
            GamepadTarget.X => new SolidColorBrush(Color.FromRgb(0x1E, 0x3A, 0x5F)), // Blue
            GamepadTarget.Y => new SolidColorBrush(Color.FromRgb(0x5C, 0x43, 0x19)), // Amber
            _ => fallback
        };
    }

    private static string GetCompactTargetName(GamepadTarget target, ControllerType type) => target switch
    {
        GamepadTarget.A => type == ControllerType.DualShock4 ? "✕" : "A",
        GamepadTarget.B => type == ControllerType.DualShock4 ? "○" : "B",
        GamepadTarget.X => type == ControllerType.DualShock4 ? "□" : "X",
        GamepadTarget.Y => type == ControllerType.DualShock4 ? "△" : "Y",
        GamepadTarget.DPadUp => "▲",
        GamepadTarget.DPadDown => "▼",
        GamepadTarget.DPadLeft => "◀",
        GamepadTarget.DPadRight => "▶",
        GamepadTarget.LeftStickClick => type == ControllerType.DualShock4 ? "L3" : "LS",
        GamepadTarget.RightStickClick => type == ControllerType.DualShock4 ? "R3" : "RS",
        GamepadTarget.LeftStickUp => "↑",
        GamepadTarget.LeftStickDown => "↓",
        GamepadTarget.LeftStickLeft => "←",
        GamepadTarget.LeftStickRight => "→",
        GamepadTarget.Back => type == ControllerType.DualShock4 ? "Share" : "View",
        GamepadTarget.Start => type == ControllerType.DualShock4 ? "Opt" : "Menu",
        GamepadTarget.Guide => type == ControllerType.DualShock4 ? "PS" : "Guide",
        GamepadTarget.TouchpadClick => "Touchpad",
        _ => GamepadTargetLabels.GetLabel(target, type)
    };

    private void OnTargetButtonClick(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: string tagName } && Enum.TryParse<GamepadTarget>(tagName, out var target))
            TargetClicked?.Invoke(target);
    }
}
