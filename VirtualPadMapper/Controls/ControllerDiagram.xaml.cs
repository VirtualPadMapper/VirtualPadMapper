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
        LayoutTitleText.Text = isPs ? "DUALSHOCK LAYOUT (PLAYSTATION / REMOTE PLAY)" : "XBOX LAYOUT (XINPUT)";
        LayoutTitleText.Foreground = new SolidColorBrush(isPs
            ? Color.FromRgb(0x60, 0xA5, 0xFA)
            : Color.FromRgb(0x4A, 0xDE, 0x80));

        BtnTouchpad.Visibility = isPs ? Visibility.Visible : Visibility.Collapsed;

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

        var activeBg = new SolidColorBrush(isPs ? Color.FromRgb(0x1D, 0x4E, 0xD8) : Color.FromRgb(0x15, 0x80, 0x3D));
        var activeBorder = new SolidColorBrush(isPs ? Color.FromRgb(0x60, 0xA5, 0xFA) : Color.FromRgb(0x4A, 0xDE, 0x80));
        var listeningBg = new SolidColorBrush(Color.FromRgb(0x1E, 0x3A, 0x5F));
        var listeningBorder = new SolidColorBrush(Color.FromRgb(0x38, 0xBD, 0xF8));
        var normalBg = new SolidColorBrush(Color.FromRgb(0x1E, 0x25, 0x33));
        var normalBorder = new SolidColorBrush(Color.FromRgb(0x36, 0x41, 0x56));

        foreach (var (target, btn) in _buttons)
        {
            bool isListening = CapturingTarget == target;
            string shortLabel = GetCompactTargetName(target, ControllerType);
            string boundText = isListening
                ? "Listening..."
                : (boundLookup.TryGetValue(target, out var keys)
                    ? string.Join(", ", keys.Take(2))
                    : "Unbound");

            var stack = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center };
            stack.Children.Add(new TextBlock
            {
                Text = shortLabel,
                FontSize = 11,
                FontWeight = FontWeights.Bold,
                Foreground = Brushes.White,
                HorizontalAlignment = HorizontalAlignment.Center
            });
            stack.Children.Add(new TextBlock
            {
                Text = boundText,
                FontSize = 9.5,
                Foreground = isListening
                    ? new SolidColorBrush(Color.FromRgb(0x7D, 0xD3, 0xFC))
                    : (boundLookup.ContainsKey(target)
                        ? new SolidColorBrush(Color.FromRgb(0x38, 0xBD, 0xF8))
                        : new SolidColorBrush(Color.FromRgb(0x64, 0x74, 0x8B))),
                HorizontalAlignment = HorizontalAlignment.Center,
                TextTrimming = TextTrimming.CharacterEllipsis,
                MaxWidth = 110
            });

            btn.Content = stack;

            bool isPressed = activeSet is not null && activeSet.Contains(target);
            btn.Background = isListening ? listeningBg : (isPressed ? activeBg : normalBg);
            btn.BorderBrush = isListening ? listeningBorder : (isPressed ? activeBorder : normalBorder);
        }
    }

    private static string GetCompactTargetName(GamepadTarget target, ControllerType type) => target switch
    {
        GamepadTarget.DPadUp => "▲",
        GamepadTarget.DPadDown => "▼",
        GamepadTarget.DPadLeft => "◀",
        GamepadTarget.DPadRight => "▶",
        GamepadTarget.LeftStickUp => "LS Up",
        GamepadTarget.LeftStickDown => "LS Down",
        GamepadTarget.LeftStickLeft => "LS Left",
        GamepadTarget.LeftStickRight => "LS Right",
        _ => GamepadTargetLabels.GetLabel(target, type)
    };

    private void OnTargetButtonClick(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: string tagName } && Enum.TryParse<GamepadTarget>(tagName, out var target))
            TargetClicked?.Invoke(target);
    }
}
