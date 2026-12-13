namespace VirtualPadMapper.Models;

/// <summary>
/// Maps a single physical keyboard/mouse input to a virtual gamepad button, trigger, or stick direction.
/// </summary>
public sealed class MappingEntry
{
    public InputSource Source { get; set; } = new();
    public GamepadTarget Target { get; set; } = GamepadTarget.A;
    public bool SuppressOriginal { get; set; } = true;

    public MappingEntry() { }

    public MappingEntry(InputSource source, GamepadTarget target, bool suppressOriginal = true)
    {
        Source = source;
        Target = target;
        SuppressOriginal = suppressOriginal;
    }
}
