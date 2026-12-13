namespace VirtualPadMapper.Models;

public sealed class RadialSlice
{
    public string Label { get; set; } = "Slice";
    public GamepadTarget Target { get; set; } = GamepadTarget.A;
    public int HoldMs { get; set; } = 90;

    public RadialSlice() { }

    public RadialSlice(string label, GamepadTarget target, int holdMs = 90)
    {
        Label = label;
        Target = target;
        HoldMs = holdMs;
    }
}

/// <summary>
/// Configures an on-screen radial pie menu triggered by holding a hotkey or mouse button.
/// </summary>
public sealed class RadialMenuSettings
{
    public bool Enabled { get; set; } = false;
    public InputSource Trigger { get; set; } = InputSource.FromMouse(MouseButtonKind.Middle);
    public List<RadialSlice> Slices { get; set; } = [];

    public static List<RadialSlice> CreateDefaultSlices() =>
    [
        new("D-Pad Up", GamepadTarget.DPadUp),
        new("Y / Triangle", GamepadTarget.Y),
        new("D-Pad Right", GamepadTarget.DPadRight),
        new("B / Circle", GamepadTarget.B),
        new("D-Pad Down", GamepadTarget.DPadDown),
        new("A / Cross", GamepadTarget.A),
        new("D-Pad Left", GamepadTarget.DPadLeft),
        new("X / Square", GamepadTarget.X)
    ];
}
