using VirtualPadMapper.Models;

namespace VirtualPadMapper.Services;

/// <summary>
/// Executes simultaneous multi-button chords and timed macro step sequences without spawning extra threads.
/// </summary>
public sealed class ComboRunner
{
    private sealed class ActiveSequence
    {
        public required ComboEntry Combo { get; init; }
        public int StepIndex { get; set; }
        public long StepStartedAtMs { get; set; }
    }

    private readonly HashSet<ComboEntry> _prevPressed = new(ReferenceEqualityComparer.Instance);
    private readonly List<ActiveSequence> _activeSequences = [];

    public void Reset()
    {
        _prevPressed.Clear();
        _activeSequences.Clear();
    }

    public IEnumerable<GamepadTarget> Evaluate(
        IReadOnlyList<ComboEntry> combos,
        IReadOnlySet<InputSource>? pressedSources,
        long nowMs)
    {
        var output = new List<GamepadTarget>();

        foreach (var combo in combos)
        {
            if (combo.Steps.Count == 0)
                continue;

            bool isPressed = pressedSources is not null && pressedSources.Contains(combo.Trigger);
            bool wasPressed = _prevPressed.Contains(combo);

            if (combo.SimultaneousChord)
            {
                if (isPressed)
                {
                    foreach (var step in combo.Steps)
                        output.Add(step.Target);
                }
            }
            else if (isPressed && !wasPressed)
            {
                // Restart or enqueue sequence on rising edge.
                _activeSequences.RemoveAll(s => ReferenceEquals(s.Combo, combo));
                _activeSequences.Add(new ActiveSequence
                {
                    Combo = combo,
                    StepIndex = 0,
                    StepStartedAtMs = nowMs
                });
            }

            if (isPressed)
                _prevPressed.Add(combo);
            else
                _prevPressed.Remove(combo);
        }

        for (int i = _activeSequences.Count - 1; i >= 0; i--)
        {
            var seq = _activeSequences[i];
            if (seq.StepIndex >= seq.Combo.Steps.Count)
            {
                _activeSequences.RemoveAt(i);
                continue;
            }

            var step = seq.Combo.Steps[seq.StepIndex];
            long holdMs = Math.Max(10, step.HoldMs);
            long totalMs = holdMs + Math.Max(0, step.DelayAfterMs);
            long elapsed = nowMs - seq.StepStartedAtMs;

            if (elapsed < holdMs)
            {
                output.Add(step.Target);
            }
            else if (elapsed >= totalMs)
            {
                seq.StepIndex++;
                seq.StepStartedAtMs = nowMs;
                if (seq.StepIndex < seq.Combo.Steps.Count)
                    output.Add(seq.Combo.Steps[seq.StepIndex].Target);
                else
                    _activeSequences.RemoveAt(i);
            }
        }

        return output;
    }
}
