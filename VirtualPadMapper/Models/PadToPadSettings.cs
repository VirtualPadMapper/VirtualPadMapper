namespace VirtualPadMapper.Models;

public sealed class PadToPadOverride
{
    public GamepadTarget SourceButton { get; set; } = GamepadTarget.A;
    public GamepadTarget TargetButton { get; set; } = GamepadTarget.A;

    public PadToPadOverride() { }

    public PadToPadOverride(GamepadTarget sourceButton, GamepadTarget targetButton)
    {
        SourceButton = sourceButton;
        TargetButton = targetButton;
    }
}

/// <summary>
/// Configures controller-to-virtual-controller remapping with stick curve/deadzone and rumble forwarding.
/// </summary>
public sealed class PadToPadSettings
{
    public bool ForwardRumble { get; set; } = true;
    public double StickDeadzone { get; set; } = 0.10;
    public double StickCurve { get; set; } = 1.0;
    public List<PadToPadOverride> ButtonOverrides { get; set; } = [];
}
