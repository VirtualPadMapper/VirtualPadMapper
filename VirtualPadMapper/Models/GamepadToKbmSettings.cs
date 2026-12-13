namespace VirtualPadMapper.Models;

public sealed class GamepadToKbmEntry
{
    public GamepadTarget PhysicalButton { get; set; } = GamepadTarget.A;
    public InputSource Output { get; set; } = InputSource.FromKey(0x20);

    public GamepadToKbmEntry() { }

    public GamepadToKbmEntry(GamepadTarget physicalButton, InputSource output)
    {
        PhysicalButton = physicalButton;
        Output = output;
    }
}

/// <summary>
/// Configures reverse mode: translating a real physical gamepad into synthetic Windows keyboard &amp; mouse input.
/// </summary>
public sealed class GamepadToKbmSettings
{
    public bool StickToMouseEnabled { get; set; } = true;
    public StickTarget MouseStick { get; set; } = StickTarget.RightStick;
    public double MouseSpeed { get; set; } = 14.0;
    public double StickDeadzone { get; set; } = 0.15;
    public bool LeftStickToWasd { get; set; } = true;
    public List<GamepadToKbmEntry> Bindings { get; set; } = [];

    public static List<GamepadToKbmEntry> CreateDefaultBindings() =>
    [
        new(GamepadTarget.A, InputSource.FromKey(0x20)), // A -> Space
        new(GamepadTarget.B, InputSource.FromKey(0x43)), // B -> C
        new(GamepadTarget.X, InputSource.FromKey(0x52)), // X -> R
        new(GamepadTarget.Y, InputSource.FromKey(0x51)), // Y -> Q
        new(GamepadTarget.RightTrigger, InputSource.FromMouse(MouseButtonKind.Left)),  // RT -> LMB
        new(GamepadTarget.LeftTrigger, InputSource.FromMouse(MouseButtonKind.Right)),  // LT -> RMB
        new(GamepadTarget.RightBumper, InputSource.FromKey(0x45)), // RB -> E
        new(GamepadTarget.LeftBumper, InputSource.FromKey(0x47)),  // LB -> G
        new(GamepadTarget.Start, InputSource.FromKey(0x1B)),       // Start -> Escape
        new(GamepadTarget.Back, InputSource.FromKey(0x09)),        // Back -> Tab
        new(GamepadTarget.DPadUp, InputSource.FromMouse(MouseButtonKind.WheelUp)),
        new(GamepadTarget.DPadDown, InputSource.FromMouse(MouseButtonKind.WheelDown))
    ];
}
