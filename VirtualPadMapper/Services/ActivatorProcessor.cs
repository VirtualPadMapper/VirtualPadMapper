using VirtualPadMapper.Models;

namespace VirtualPadMapper.Services;

/// <summary>
/// Evaluates Normal, SingleTap, DoubleTap, and LongPress activators cleanly on each engine tick.
/// </summary>
public sealed class ActivatorProcessor
{
    private const long SingleTapMaxHoldMs = 280;
    private const long DoubleTapWindowMs = 300;
    private const long LongPressThresholdMs = 350;
    private const long TapPulseMs = 70;

    private sealed class KeyTimingState
    {
        public bool WasPressed;
        public long LastPressMs;
        public long LastReleaseMs = long.MinValue / 2;
        public long SingleTapPulseUntilMs;
        public long DoubleTapPulseUntilMs;
        public long LastEvaluatedTickMs = long.MinValue;
    }

    private readonly Dictionary<InputSource, KeyTimingState> _states = new();

    public void Reset() => _states.Clear();

    public bool Evaluate(MappingEntry entry, bool physPressed, long nowMs)
    {
        if (entry.Activator == ActivatorType.Normal)
            return physPressed;

        if (!_states.TryGetValue(entry.Source, out var state))
        {
            state = new KeyTimingState();
            _states[entry.Source] = state;
        }

        // Update edge transitions at most once per tick timestamp for a given physical source
        // so multiple mappings sharing one physical key see identical tap/hold events.
        if (state.LastEvaluatedTickMs != nowMs)
        {
            state.LastEvaluatedTickMs = nowMs;

            if (physPressed && !state.WasPressed)
            {
                if (nowMs - state.LastPressMs <= DoubleTapWindowMs)
                    state.DoubleTapPulseUntilMs = nowMs + TapPulseMs;

                state.LastPressMs = nowMs;
            }
            else if (!physPressed && state.WasPressed)
            {
                long heldMs = nowMs - state.LastPressMs;
                state.LastReleaseMs = nowMs;
                if (heldMs < SingleTapMaxHoldMs)
                    state.SingleTapPulseUntilMs = nowMs + TapPulseMs;
            }

            state.WasPressed = physPressed;
        }

        return entry.Activator switch
        {
            ActivatorType.SingleTap => nowMs < state.SingleTapPulseUntilMs,
            ActivatorType.DoubleTap => nowMs < state.DoubleTapPulseUntilMs,
            ActivatorType.LongPress => physPressed && (nowMs - state.LastPressMs) >= LongPressThresholdMs,
            _ => physPressed
        };
    }
}
