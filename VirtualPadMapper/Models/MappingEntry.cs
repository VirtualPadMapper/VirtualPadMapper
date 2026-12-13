namespace VirtualPadMapper.Models;

public enum BindingMode
{
    Hold,
    Toggle,
    Turbo
}

/// <summary>
/// Maps a single physical keyboard/mouse input to a virtual gamepad button, trigger, or stick direction.
/// </summary>
public sealed class MappingEntry
{
    public InputSource Source { get; set; } = new();
    public GamepadTarget Target { get; set; } = GamepadTarget.A;
    public bool SuppressOriginal { get; set; } = true;
    public BindingMode Mode { get; set; } = BindingMode.Hold;
    public int TurboRateHz { get; set; } = 10;
    public bool ShiftLayerOnly { get; set; } = false;

    public MappingEntry() { }

    public MappingEntry(
        InputSource source,
        GamepadTarget target,
        bool suppressOriginal = true,
        BindingMode mode = BindingMode.Hold,
        int turboRateHz = 10,
        bool shiftLayerOnly = false)
    {
        Source = source;
        Target = target;
        SuppressOriginal = suppressOriginal;
        Mode = mode;
        TurboRateHz = turboRateHz;
        ShiftLayerOnly = shiftLayerOnly;
    }
}
