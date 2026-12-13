using VirtualPadMapper.Models;

namespace VirtualPadMapper.Services;

/// <summary>
/// Orchestrates active remapping: reads physical input state, translates mouse/keyboard to virtual gamepad
/// state at ~125 Hz, submits to ViGEmBus, and notifies the UI visualizer.
/// </summary>
public sealed class RemapEngine : IDisposable
{
    private readonly InputHookService _hooks = new();
    private readonly MouseToStickMapper _mouseMapper = new();
    private readonly VirtualControllerService _controller = new();

    private readonly object _stateLock = new();
    private RemapProfile _profile = RemapProfile.CreateDefaultFpsProfile();
    private CancellationTokenSource? _loopCts;
    private Task? _loopTask;
    private bool _disposed;

    public bool IsActive { get; private set; }
    public string LastStatusMessage { get; private set; } = "Idle";

    public event Action<bool, string>? ActiveStateChanged;
    public event Action<VirtualGamepadState>? StateUpdated;

    public RemapEngine()
    {
        _hooks.RawMouseDeltaReceived += OnRawMouseDelta;
        _hooks.ToggleHotkeyTriggered += OnToggleHotkeyTriggered;
        _hooks.EmergencyStopTriggered += OnEmergencyStopTriggered;
        AppDomain.CurrentDomain.UnhandledException += OnUnhandledException;
    }

    public RemapProfile CurrentProfile
    {
        get
        {
            lock (_stateLock)
                return _profile;
        }
    }

    public void SetProfile(RemapProfile profile)
    {
        lock (_stateLock)
            _profile = profile;

        if (IsActive)
            _hooks.UpdateProfileConfig(profile);
    }

    public static DriverStatus CheckDriverStatus() => VirtualControllerService.CheckDriverStatus();

    public void StartCapture(Action<InputSource> onCaptured) => _hooks.StartCapture(onCaptured);

    public void CancelCapture() => _hooks.CancelCapture();

    public void ProcessRawInputMessage(IntPtr lParam) => _hooks.ProcessRawInputMessage(lParam);

    public bool Start(out string message)
    {
        if (IsActive)
        {
            message = "Remapping is already active.";
            return true;
        }

        RemapProfile profileSnapshot;
        lock (_stateLock)
            profileSnapshot = _profile;

        try
        {
            _controller.Connect(profileSnapshot.ControllerType);
        }
        catch (Exception ex)
        {
            message = $"Could not start virtual {profileSnapshot.ControllerType} controller: {ex.Message}";
            LastStatusMessage = message;
            ActiveStateChanged?.Invoke(false, message);
            return false;
        }

        _mouseMapper.Reset();
        _hooks.StartRemapping(profileSnapshot);

        _loopCts = new CancellationTokenSource();
        var token = _loopCts.Token;
        _loopTask = Task.Run(() => RunTickLoopAsync(token), token);

        IsActive = true;
        message = $"Active ({profileSnapshot.ControllerType}) — press {profileSnapshot.ToggleHotkey.DisplayName} to stop.";
        LastStatusMessage = message;
        ActiveStateChanged?.Invoke(true, message);
        return true;
    }

    public void Stop(string reason = "Stopped by user.")
    {
        if (!IsActive && _loopCts is null)
            return;

        IsActive = false;
        _hooks.StopRemapping();
        _mouseMapper.Reset();

        var cts = _loopCts;
        _loopCts = null;
        if (cts is not null)
        {
            cts.Cancel();
            try { _loopTask?.Wait(300); } catch { /* Ignore cancellation */ }
            cts.Dispose();
        }
        _loopTask = null;

        _controller.Disconnect();

        var neutral = new VirtualGamepadState();
        LastStatusMessage = reason;
        StateUpdated?.Invoke(neutral);
        ActiveStateChanged?.Invoke(false, reason);
    }

    public void Toggle()
    {
        if (IsActive)
            Stop($"Stopped via hotkey ({CurrentProfile.ToggleHotkey.DisplayName}).");
        else
            Start(out _);
    }

    /// <summary>
    /// Allows testing mouse-to-stick deadzone behavior in the UI visualizer without activating ViGEmBus.
    /// </summary>
    public VirtualGamepadState PreviewMouseDelta(int dx, int dy)
    {
        RemapProfile profile;
        lock (_stateLock)
            profile = _profile;

        _mouseMapper.AddRawDelta(dx, dy);
        var (sx, sy) = _mouseMapper.ComputeStick(profile.MouseAim);

        var preview = new VirtualGamepadState();
        if (profile.MouseAim.TargetStick == StickTarget.RightStick)
        {
            preview.RightStickX = sx;
            preview.RightStickY = sy;
        }
        else
        {
            preview.LeftStickX = sx;
            preview.LeftStickY = sy;
        }

        StateUpdated?.Invoke(preview);
        return preview;
    }

    private void OnRawMouseDelta(int dx, int dy) => _mouseMapper.AddRawDelta(dx, dy);

    private void OnToggleHotkeyTriggered()
    {
        if (IsActive)
            Stop($"Stopped via hotkey ({CurrentProfile.ToggleHotkey.DisplayName}).");
        else
            Start(out _);
    }

    private void OnEmergencyStopTriggered(string reason)
    {
        if (IsActive)
            Stop(reason);
    }

    private void OnUnhandledException(object sender, UnhandledExceptionEventArgs e)
    {
        _hooks.Dispose();
        _controller.Dispose();
    }

    private async Task RunTickLoopAsync(CancellationToken ct)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromMilliseconds(8)); // ~125 Hz
        int uiDivider = 0;

        try
        {
            while (await timer.WaitForNextTickAsync(ct).ConfigureAwait(false))
            {
                RemapProfile profile;
                lock (_stateLock)
                    profile = _profile;

                var state = BuildGamepadState(profile);
                _controller.UpdateState(state);

                uiDivider++;
                if (uiDivider >= 3) // ~41 Hz UI refresh
                {
                    uiDivider = 0;
                    StateUpdated?.Invoke(state.Clone());
                }
            }
        }
        catch (OperationCanceledException)
        {
            // Normal shutdown.
        }
    }

    private VirtualGamepadState BuildGamepadState(RemapProfile profile)
    {
        var state = new VirtualGamepadState();
        var pressed = _hooks.GetPressedSourcesSnapshot();
        var pressedSet = pressed.Count > 0 ? new HashSet<InputSource>(pressed) : null;

        if (pressedSet is not null)
        {
            foreach (var entry in profile.Mappings)
            {
                if (pressedSet.Contains(entry.Source))
                    state.PressedTargets.Add(entry.Target);
            }
        }

        state.LeftTrigger = state.IsPressed(GamepadTarget.LeftTrigger) ? (byte)255 : (byte)0;
        state.RightTrigger = state.IsPressed(GamepadTarget.RightTrigger) ? (byte)255 : (byte)0;

        double leftDeflection = Math.Clamp(profile.StickKeyboard.LeftStickDeflection, 0.1, 1.0);
        if (profile.StickKeyboard.WalkModifierVirtualKey is int walkVk && _hooks.IsKeyPressed(walkVk))
            leftDeflection = Math.Clamp(profile.StickKeyboard.WalkDeflection, 0.1, 1.0);

        double kbLx = (state.IsPressed(GamepadTarget.LeftStickRight) ? 1.0 : 0.0)
                    - (state.IsPressed(GamepadTarget.LeftStickLeft) ? 1.0 : 0.0);
        double kbLy = (state.IsPressed(GamepadTarget.LeftStickUp) ? 1.0 : 0.0)
                    - (state.IsPressed(GamepadTarget.LeftStickDown) ? 1.0 : 0.0);

        if (kbLx != 0 && kbLy != 0)
        {
            const double invSqrt2 = 0.7071067811865475;
            kbLx *= invSqrt2;
            kbLy *= invSqrt2;
        }
        state.LeftStickX = kbLx * leftDeflection;
        state.LeftStickY = kbLy * leftDeflection;

        double kbRx = (state.IsPressed(GamepadTarget.RightStickRight) ? 1.0 : 0.0)
                    - (state.IsPressed(GamepadTarget.RightStickLeft) ? 1.0 : 0.0);
        double kbRy = (state.IsPressed(GamepadTarget.RightStickUp) ? 1.0 : 0.0)
                    - (state.IsPressed(GamepadTarget.RightStickDown) ? 1.0 : 0.0);

        if (kbRx != 0 && kbRy != 0)
        {
            const double invSqrt2 = 0.7071067811865475;
            kbRx *= invSqrt2;
            kbRy *= invSqrt2;
        }
        state.RightStickX = kbRx;
        state.RightStickY = kbRy;

        if (profile.MouseAim.Enabled)
        {
            var (mx, my) = _mouseMapper.ComputeStick(profile.MouseAim);
            if (profile.MouseAim.TargetStick == StickTarget.RightStick)
            {
                state.RightStickX = Math.Clamp(state.RightStickX + mx, -1.0, 1.0);
                state.RightStickY = Math.Clamp(state.RightStickY + my, -1.0, 1.0);
            }
            else
            {
                state.LeftStickX = Math.Clamp(state.LeftStickX + mx, -1.0, 1.0);
                state.LeftStickY = Math.Clamp(state.LeftStickY + my, -1.0, 1.0);
            }
        }

        return state;
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;

        AppDomain.CurrentDomain.UnhandledException -= OnUnhandledException;
        Stop("Application closed.");
        _hooks.Dispose();
        _controller.Dispose();
    }
}
