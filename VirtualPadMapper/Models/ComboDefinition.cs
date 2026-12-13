namespace VirtualPadMapper.Models;

/// <summary>
/// A single timed output step inside a macro combo sequence.
/// </summary>
public sealed class ComboStep
{
    public GamepadTarget Target { get; set; } = GamepadTarget.A;
    public int HoldMs { get; set; } = 60;
    public int DelayAfterMs { get; set; } = 40;

    public ComboStep() { }

    public ComboStep(GamepadTarget target, int holdMs = 60, int delayAfterMs = 40)
    {
        Target = target;
        HoldMs = holdMs;
        DelayAfterMs = delayAfterMs;
    }
}

/// <summary>
/// Maps one physical key/mouse trigger to either a simultaneous multi-button chord or a timed macro sequence.
/// </summary>
public sealed class ComboEntry
{
    public string Name { get; set; } = "New Combo";
    public InputSource Trigger { get; set; } = InputSource.FromKey(0x46); // F
    public bool SuppressOriginal { get; set; } = true;
    public bool SimultaneousChord { get; set; } = false;
    public List<ComboStep> Steps { get; set; } = [];
}
