namespace VirtualPadMapper.Models;

/// <summary>
/// Instantaneous state snapshot of the virtual controller sent to ViGEmBus and UI visualizers.
/// Stick coordinates are normalized to [-1.0, 1.0] where +Y is Up.
/// </summary>
public sealed class VirtualGamepadState
{
    public HashSet<GamepadTarget> PressedTargets { get; } = [];
    public double LeftStickX { get; set; }
    public double LeftStickY { get; set; }
    public double RightStickX { get; set; }
    public double RightStickY { get; set; }
    public byte LeftTrigger { get; set; }
    public byte RightTrigger { get; set; }
    public bool IsAdsActive { get; set; }
    public bool IsShiftLayerActive { get; set; }
    public bool IsPausedByFocus { get; set; }

    public bool IsPressed(GamepadTarget target) => PressedTargets.Contains(target);

    public VirtualGamepadState Clone()
    {
        var copy = new VirtualGamepadState
        {
            LeftStickX = LeftStickX,
            LeftStickY = LeftStickY,
            RightStickX = RightStickX,
            RightStickY = RightStickY,
            LeftTrigger = LeftTrigger,
            RightTrigger = RightTrigger,
            IsAdsActive = IsAdsActive,
            IsShiftLayerActive = IsShiftLayerActive,
            IsPausedByFocus = IsPausedByFocus
        };
        foreach (var t in PressedTargets)
            copy.PressedTargets.Add(t);
        return copy;
    }
}
