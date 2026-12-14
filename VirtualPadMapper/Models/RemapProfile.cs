using System.ComponentModel;
using System.Text.Json.Serialization;

namespace VirtualPadMapper.Models;

/// <summary>
/// Complete saved remapping configuration including controller target, bindings, mouse aim, and hotkeys.
/// </summary>
public sealed class RemapProfile : INotifyPropertyChanged
{
    private string _name = "Default FPS";
    private int? _quickSwitchFunctionKey;

    public string Name
    {
        get => _name;
        set
        {
            if (_name != value)
            {
                _name = value;
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Name)));
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(DisplayLabel)));
            }
        }
    }

    public int? QuickSwitchFunctionKey
    {
        get => _quickSwitchFunctionKey;
        set
        {
            int? normalized = value is >= 1 and <= 8 ? value : null;
            if (_quickSwitchFunctionKey != normalized)
            {
                _quickSwitchFunctionKey = normalized;
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(QuickSwitchFunctionKey)));
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(DisplayLabel)));
            }
        }
    }

    [JsonIgnore]
    public string DisplayLabel => QuickSwitchFunctionKey is >= 1 and <= 8
        ? $"[F{QuickSwitchFunctionKey}] {Name}"
        : Name;

    public RemapDirection Direction { get; set; } = RemapDirection.KeyboardMouseToVirtualPad;
    public ControllerType ControllerType { get; set; } = ControllerType.Xbox360;
    public List<MappingEntry> Mappings { get; set; } = [];
    public List<ComboEntry> Combos { get; set; } = [];
    public MouseAimSettings MouseAim { get; set; } = new();
    public StickKeyboardSettings StickKeyboard { get; set; } = new();
    public HotkeyConfig ToggleHotkey { get; set; } = new();
    public StartHotkeyConfig StartHotkey { get; set; } = new();
    public InputSource? ShiftModifierSource { get; set; }
    public WindowFocusSettings FocusSettings { get; set; } = new();
    public OverlaySettings Overlay { get; set; } = new();
    public GamepadToKbmSettings PadToKbm { get; set; } = new();
    public PadToPadSettings PadToPad { get; set; } = new();
    public GyroSettings Gyro { get; set; } = new();
    public RadialMenuSettings RadialMenu { get; set; } = new();
    public DeviceSelectionSettings Devices { get; set; } = new();

    public event PropertyChangedEventHandler? PropertyChanged;

    public static RemapProfile CreateDefaultFpsProfile() => new()
    {
        Name = "Default FPS",
        ControllerType = ControllerType.Xbox360,
        Mappings =
        [
            // Movement (WASD -> Left Stick)
            new MappingEntry(InputSource.FromKey(0x57), GamepadTarget.LeftStickUp),    // W
            new MappingEntry(InputSource.FromKey(0x53), GamepadTarget.LeftStickDown),  // S
            new MappingEntry(InputSource.FromKey(0x41), GamepadTarget.LeftStickLeft),  // A
            new MappingEntry(InputSource.FromKey(0x44), GamepadTarget.LeftStickRight), // D

            // Face buttons
            new MappingEntry(InputSource.FromKey(0x52), GamepadTarget.X),              // R -> X (Reload)
            new MappingEntry(InputSource.FromKey(0x20), GamepadTarget.A),              // Space -> A (Jump)
            new MappingEntry(InputSource.FromKey(0x43), GamepadTarget.B),              // C -> B (Crouch)
            new MappingEntry(InputSource.FromKey(0x51), GamepadTarget.Y),              // Q -> Y (Swap Weapon)

            // Triggers & Bumpers
            new MappingEntry(InputSource.FromMouse(MouseButtonKind.Left), GamepadTarget.RightTrigger),  // LMB -> RT
            new MappingEntry(InputSource.FromMouse(MouseButtonKind.Right), GamepadTarget.LeftTrigger),  // RMB -> LT
            new MappingEntry(InputSource.FromKey(0x45), GamepadTarget.RightBumper),    // E -> RB
            new MappingEntry(InputSource.FromKey(0x47), GamepadTarget.LeftBumper),     // G -> LB

            // Stick Clicks & System
            new MappingEntry(InputSource.FromKey(0xA0), GamepadTarget.LeftStickClick), // LShift -> LS Click
            new MappingEntry(InputSource.FromKey(0x56), GamepadTarget.RightStickClick),// V -> RS Click
            new MappingEntry(InputSource.FromKey(0x09), GamepadTarget.Back),           // Tab -> Back
            new MappingEntry(InputSource.FromKey(0x1B), GamepadTarget.Start),          // Escape -> Start

            // D-Pad
            new MappingEntry(InputSource.FromKey(0x26), GamepadTarget.DPadUp),         // Up Arrow
            new MappingEntry(InputSource.FromKey(0x28), GamepadTarget.DPadDown),       // Down Arrow
            new MappingEntry(InputSource.FromKey(0x25), GamepadTarget.DPadLeft),       // Left Arrow
            new MappingEntry(InputSource.FromKey(0x27), GamepadTarget.DPadRight),      // Right Arrow
        ],
        MouseAim = new MouseAimSettings
        {
            Enabled = true,
            TargetStick = StickTarget.RightStick,
            SensitivityX = 1.2,
            SensitivityY = 1.2,
            AntiDeadzone = 0.18,
            DeadzoneShape = DeadzoneShape.Circular,
            ResponseCurve = 1.0,
            Smoothing = 0.25,
            MinInputThreshold = 0.4,
            MaxDeltaForFullDeflection = 45.0,
            InvertY = false
        },
        StickKeyboard = new StickKeyboardSettings
        {
            LeftStickDeflection = 1.0,
            WalkModifierVirtualKey = null,
            WalkDeflection = 0.45
        },
        ToggleHotkey = new HotkeyConfig
        {
            RequireCtrl = true,
            RequireAlt = true,
            RequireShift = false,
            VirtualKeyCode = 0x23, // End
            AutoDisableOnDesktopSwitch = true
        },
        PadToKbm = new GamepadToKbmSettings
        {
            Bindings = GamepadToKbmSettings.CreateDefaultBindings()
        },
        RadialMenu = new RadialMenuSettings
        {
            Slices = RadialMenuSettings.CreateDefaultSlices()
        }
    };
}
