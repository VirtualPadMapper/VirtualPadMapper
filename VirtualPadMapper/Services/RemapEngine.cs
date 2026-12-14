using VirtualPadMapper.Models;
using VirtualPadMapper.Native;

namespace VirtualPadMapper.Services;

/// <summary>
/// Orchestrates all remapping directions:
/// 1) Keyboard &amp; Mouse -> Virtual Xbox/DualShock Pad (with activators, combos, ramp-up, radial menu, gyro)
/// 2) Physical Controller -> Windows Keyboard &amp; Mouse
/// 3) Physical Controller -> Virtual Xbox/DualShock Pad (with overrides, curves, rumble, gyro)
/// </summary>
public sealed class RemapEngine : IDisposable
{
    private readonly InputHookService _hooks = new();
    private readonly MouseToStickMapper _mouseMapper = new();
    private readonly VirtualControllerService _controller = new();
    private readonly PhysicalGamepadService _physicalPad = new();
    private readonly KbmOutputService _kbmOutput = new();
    private readonly ActivatorProcessor _activators = new();
    private readonly ComboRunner _comboRunner = new();

    private readonly object _stateLock = new();
    private readonly Dictionary<MappingEntry, bool> _toggleStates = new(ReferenceEqualityComparer.Instance);
    private readonly HashSet<MappingEntry> _prevPressedForToggle = new(ReferenceEqualityComparer.Instance);

    private RemapProfile _profile = RemapProfile.CreateDefaultFpsProfile();
    private CancellationTokenSource? _loopCts;
    private Task? _loopTask;
    private bool _disposed;

    // Smooth WASD ramp-up & radial menu / gyro state
    private double _rampedLeftX;
    private double _rampedLeftY;
    private long _lastTickMs;
    private bool _radialMenuOpen;
    private GamepadTarget? _radialPulseTarget;
    private long _radialPulseUntilMs;

    private double _latestGyroYaw;
    private double _latestGyroPitch;
    private long _latestGyroTickMs;

    public bool IsActive { get; private set; }
    public bool IsPausedByFocus { get; private set; }
    public string LastStatusMessage { get; private set; } = "Idle";

    public event Action<bool, string>? ActiveStateChanged;
    public event Action<VirtualGamepadState>? StateUpdated;
    public event Action<int>? QuickSwitchHotkeyTriggered;
    public event Action? RadialMenuOpenRequested;
    public event Action? RadialMenuCloseRequested;

    public RemapEngine()
    {
        _hooks.RawMouseDeltaReceived += OnRawMouseDelta;
        _hooks.RawHidReportReceived += OnRawHidReport;
        _hooks.ToggleHotkeyTriggered += OnToggleHotkeyTriggered;
        _hooks.StartHotkeyTriggered += OnStartHotkeyTriggered;
        _hooks.QuickSwitchHotkeyTriggered += slot => QuickSwitchHotkeyTriggered?.Invoke(slot);
        _hooks.EmergencyStopTriggered += OnEmergencyStopTriggered;
        _controller.RumbleReceived += OnVirtualRumbleReceived;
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

        _hooks.UpdateProfileConfig(profile);

        if (IsActive && !profile.FocusSettings.AutoPauseWhenUnfocused && IsPausedByFocus)
        {
            IsPausedByFocus = false;
            _hooks.SetFocusSuspended(false);
        }
    }

    public static DriverStatus CheckDriverStatus() => VirtualControllerService.CheckDriverStatus();

    public void StartCapture(Action<InputSource> onCaptured) => _hooks.StartCapture(onCaptured);

    public void CancelCapture() => _hooks.CancelCapture();

    public bool TryCompleteCapture(InputSource source) => _hooks.TryCompleteCapture(source);

    public void SetCaptureExcludeRect(int left, int top, int right, int bottom) =>
        _hooks.SetCaptureExcludeRect(left, top, right, bottom);

    public void ClearCaptureExcludeRect() => _hooks.ClearCaptureExcludeRect();

    public void SetQuickSwitchSlots(IEnumerable<int> functionKeySlots) => _hooks.SetQuickSwitchSlots(functionKeySlots);

    public void StartDeviceDetect(InputDeviceKind kind, Action<string> onDetected) => _hooks.StartDeviceDetect(kind, onDetected);

    public void CancelDeviceDetect() => _hooks.CancelDeviceDetect();

    public void ProcessRawInputMessage(IntPtr lParam) => _hooks.ProcessRawInputMessage(lParam);

    public void TriggerRadialSlice(RadialSlice slice)
    {
        _radialPulseTarget = slice.Target;
        _radialPulseUntilMs = Environment.TickCount64 + Math.Clamp(slice.HoldMs, 30, 500);
    }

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

        bool needsVirtualPad = profileSnapshot.Direction != RemapDirection.PhysicalPadToKeyboardMouse;
        if (needsVirtualPad)
        {
            try
            {
                _controller.Connect(profileSnapshot.ControllerType);
            }
            catch (Exception ex)
            {
                message = $"Could not start virtual {ControllerTypeLabels.GetLabel(profileSnapshot.ControllerType)} controller: {ex.Message}";
                LastStatusMessage = message;
                ActiveStateChanged?.Invoke(false, message);
                return false;
            }
        }

        ResetDynamicBindingStates();
        _mouseMapper.Reset();
        _kbmOutput.ReleaseAll();
        _hooks.StartRemapping(profileSnapshot);
        _lastTickMs = Environment.TickCount64;

        IsPausedByFocus = false;
        if (profileSnapshot.FocusSettings.AutoPauseWhenUnfocused)
        {
            bool focused = WindowFocusSettings.MatchesProcess(
                Win32Input.GetForegroundProcessName(),
                profileSnapshot.FocusSettings.TargetProcessNames);
            if (!focused)
            {
                IsPausedByFocus = true;
                _hooks.SetFocusSuspended(true);
            }
        }

        _loopCts = new CancellationTokenSource();
        var token = _loopCts.Token;
        _loopTask = Task.Run(() => RunTickLoopAsync(token), token);

        IsActive = true;
        string modeText = profileSnapshot.Direction switch
        {
            RemapDirection.PhysicalPadToKeyboardMouse => "Controller → KBM",
            RemapDirection.PhysicalPadToVirtualPad => $"Controller → {ControllerTypeLabels.GetLabel(profileSnapshot.ControllerType)}",
            _ => ControllerTypeLabels.GetLabel(profileSnapshot.ControllerType)
        };
        message = IsPausedByFocus
            ? $"Paused — waiting for target window ({profileSnapshot.FocusSettings.TargetProcessNames})..."
            : $"Active ({modeText}) — press {profileSnapshot.ToggleHotkey.DisplayName} to stop.";
        LastStatusMessage = message;
        ActiveStateChanged?.Invoke(true, message);
        return true;
    }

    public void Stop(string reason = "Stopped by user.")
    {
        if (!IsActive && _loopCts is null)
            return;

        IsActive = false;
        IsPausedByFocus = false;
        _hooks.StopRemapping();
        _mouseMapper.Reset();
        _kbmOutput.ReleaseAll();
        _physicalPad.SetRumble(0, 0);
        ResetDynamicBindingStates();

        if (_radialMenuOpen)
        {
            _radialMenuOpen = false;
            RadialMenuCloseRequested?.Invoke();
        }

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

    public VirtualGamepadState PreviewMouseDelta(int dx, int dy, bool isAdsActive = false)
    {
        RemapProfile profile;
        lock (_stateLock)
            profile = _profile;

        _mouseMapper.AddRawDelta(dx, dy);
        var (sx, sy) = _mouseMapper.ComputeStick(profile.MouseAim, isAdsActive);

        var preview = new VirtualGamepadState { IsAdsActive = isAdsActive };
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

    private void ResetDynamicBindingStates()
    {
        lock (_stateLock)
        {
            _toggleStates.Clear();
            _prevPressedForToggle.Clear();
        }
        _activators.Reset();
        _comboRunner.Reset();
        _rampedLeftX = 0;
        _rampedLeftY = 0;
        _radialPulseTarget = null;
        _radialPulseUntilMs = 0;
        _latestGyroYaw = 0;
        _latestGyroPitch = 0;
    }

    private void OnRawMouseDelta(int dx, int dy) => _mouseMapper.AddRawDelta(dx, dy);

    private void OnRawHidReport(ushort vendorId, ushort productId, byte[] report)
    {
        if (HidGyroParser.TryParseSonyGyro(vendorId, productId, report, out double yaw, out double pitch))
        {
            _latestGyroYaw = yaw;
            _latestGyroPitch = pitch;
            _latestGyroTickMs = Environment.TickCount64;
        }
    }

    private void OnVirtualRumbleReceived(byte largeMotor, byte smallMotor)
    {
        RemapProfile profile;
        lock (_stateLock)
            profile = _profile;

        if (IsActive && !IsPausedByFocus &&
            profile.Direction == RemapDirection.PhysicalPadToVirtualPad &&
            profile.PadToPad.ForwardRumble)
        {
            _physicalPad.SetRumble(largeMotor, smallMotor);
        }
    }

    private void OnToggleHotkeyTriggered()
    {
        if (IsActive)
            Stop($"Stopped via hotkey ({CurrentProfile.ToggleHotkey.DisplayName}).");
        else
            Start(out _);
    }

    private void OnStartHotkeyTriggered()
    {
        if (!IsActive)
            Start(out _);
    }

    private void OnEmergencyStopTriggered(string reason)
    {
        if (IsActive)
            Stop(reason);
    }

    private void OnUnhandledException(object sender, UnhandledExceptionEventArgs e)
    {
        _kbmOutput.ReleaseAll();
        _physicalPad.SetRumble(0, 0);
        _hooks.Dispose();
        _controller.Dispose();
    }

    private async Task RunTickLoopAsync(CancellationToken ct)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromMilliseconds(8)); // ~125 Hz
        int uiDivider = 0;
        int focusDivider = 0;

        try
        {
            while (await timer.WaitForNextTickAsync(ct).ConfigureAwait(false))
            {
                RemapProfile profile;
                lock (_stateLock)
                    profile = _profile;

                long nowMs = Environment.TickCount64;
                long dtMs = Math.Clamp(nowMs - _lastTickMs, 1, 100);
                _lastTickMs = nowMs;

                focusDivider++;
                if (focusDivider >= 25)
                {
                    focusDivider = 0;
                    UpdateFocusPauseState(profile);
                }

                VirtualGamepadState state;
                if (IsPausedByFocus)
                {
                    state = new VirtualGamepadState { IsPausedByFocus = true };
                    if (profile.Direction == RemapDirection.PhysicalPadToKeyboardMouse)
                        _kbmOutput.ReleaseAll();
                    else
                        _controller.UpdateState(state);
                }
                else
                {
                    state = profile.Direction switch
                    {
                        RemapDirection.PhysicalPadToKeyboardMouse => StepPhysicalPadToKbm(profile, nowMs),
                        RemapDirection.PhysicalPadToVirtualPad => StepPhysicalPadToVirtualPad(profile, nowMs),
                        _ => StepKbmToVirtualPad(profile, nowMs, dtMs)
                    };

                    if (profile.Direction != RemapDirection.PhysicalPadToKeyboardMouse)
                        _controller.UpdateState(state);
                }

                uiDivider++;
                if (uiDivider >= 3)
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

    private VirtualGamepadState StepPhysicalPadToKbm(RemapProfile profile, long nowMs)
    {
        if (!_physicalPad.TryReadState(profile.PadToKbm.StickDeadzone, 1.0, out var phys, profile.Devices.SelectedXInputSlot))
        {
            _kbmOutput.ReleaseAll();
            return new VirtualGamepadState();
        }

        var (gyroX, gyroY) = ComputeActiveGyro(profile.Gyro, phys.LeftTrigger > 0, null, nowMs);
        double gx = profile.Gyro.Output == GyroOutputMode.MouseCursor ? gyroX : 0;
        double gy = profile.Gyro.Output == GyroOutputMode.MouseCursor ? gyroY : 0;

        _kbmOutput.ApplyState(phys, profile.PadToKbm, gx, gy);
        return phys;
    }

    private VirtualGamepadState StepPhysicalPadToVirtualPad(RemapProfile profile, long nowMs)
    {
        if (!_physicalPad.TryReadState(profile.PadToPad.StickDeadzone, profile.PadToPad.StickCurve, out var phys, profile.Devices.SelectedXInputSlot))
            return new VirtualGamepadState();

        var state = new VirtualGamepadState
        {
            LeftStickX = phys.LeftStickX,
            LeftStickY = phys.LeftStickY,
            RightStickX = phys.RightStickX,
            RightStickY = phys.RightStickY,
            LeftTrigger = phys.LeftTrigger,
            RightTrigger = phys.RightTrigger
        };

        var overrides = profile.PadToPad.ButtonOverrides;
        foreach (var target in phys.PressedTargets)
        {
            var ov = overrides.FirstOrDefault(o => o.SourceButton == target);
            state.PressedTargets.Add(ov?.TargetButton ?? target);
        }

        state.LeftTrigger = state.IsPressed(GamepadTarget.LeftTrigger)
            ? Math.Max((byte)255, phys.LeftTrigger)
            : (byte)0;
        state.RightTrigger = state.IsPressed(GamepadTarget.RightTrigger)
            ? Math.Max((byte)255, phys.RightTrigger)
            : (byte)0;

        var (gyroX, gyroY) = ComputeActiveGyro(profile.Gyro, state.LeftTrigger > 0, null, nowMs);
        if (profile.Gyro.Output == GyroOutputMode.RightStick && (gyroX != 0 || gyroY != 0))
        {
            state.RightStickX = Math.Clamp(state.RightStickX + gyroX, -1.0, 1.0);
            state.RightStickY = Math.Clamp(state.RightStickY + gyroY, -1.0, 1.0);
        }

        return state;
    }

    private VirtualGamepadState StepKbmToVirtualPad(RemapProfile profile, long nowMs, long dtMs)
    {
        var state = new VirtualGamepadState();
        var pressed = _hooks.GetPressedSourcesSnapshot();
        var pressedSet = pressed.Count > 0 ? new HashSet<InputSource>(pressed) : null;

        // Radial menu trigger check
        if (profile.RadialMenu.Enabled)
        {
            bool radialHeld = pressedSet is not null && pressedSet.Contains(profile.RadialMenu.Trigger);
            if (radialHeld && !_radialMenuOpen)
            {
                _radialMenuOpen = true;
                RadialMenuOpenRequested?.Invoke();
            }
            else if (!radialHeld && _radialMenuOpen)
            {
                _radialMenuOpen = false;
                RadialMenuCloseRequested?.Invoke();
            }
        }
        else if (_radialMenuOpen)
        {
            _radialMenuOpen = false;
            RadialMenuCloseRequested?.Invoke();
        }

        bool isShiftActive = profile.ShiftModifierSource is not null &&
                             pressedSet is not null &&
                             pressedSet.Contains(profile.ShiftModifierSource);
        state.IsShiftLayerActive = isShiftActive;

        HashSet<InputSource>? overriddenByShift = null;
        if (isShiftActive)
        {
            foreach (var entry in profile.Mappings)
            {
                if (entry.ShiftLayerOnly)
                {
                    overriddenByShift ??= [];
                    overriddenByShift.Add(entry.Source);
                }
            }
        }

        byte maxLeftTrigger = 0;
        byte maxRightTrigger = 0;

        foreach (var entry in profile.Mappings)
        {
            if (entry.ShiftLayerOnly && !isShiftActive)
                continue;
            if (!entry.ShiftLayerOnly && overriddenByShift is not null && overriddenByShift.Contains(entry.Source))
                continue;

            bool physPressed = pressedSet is not null && pressedSet.Contains(entry.Source);
            bool activated = _activators.Evaluate(entry, physPressed, nowMs);
            bool active;

            switch (entry.Mode)
            {
                case BindingMode.Toggle:
                    bool wasPressed;
                    bool currentToggle;
                    lock (_stateLock)
                    {
                        wasPressed = _prevPressedForToggle.Contains(entry);
                        if (activated && !wasPressed)
                        {
                            _prevPressedForToggle.Add(entry);
                            currentToggle = !_toggleStates.GetValueOrDefault(entry, false);
                            _toggleStates[entry] = currentToggle;
                        }
                        else
                        {
                            if (!activated && wasPressed)
                                _prevPressedForToggle.Remove(entry);
                            currentToggle = _toggleStates.GetValueOrDefault(entry, false);
                        }
                    }
                    active = currentToggle;
                    break;

                case BindingMode.Turbo:
                    if (!activated)
                    {
                        active = false;
                    }
                    else
                    {
                        long halfPeriodMs = Math.Max(15, 500 / Math.Clamp(entry.TurboRateHz, 1, 30));
                        active = (nowMs / halfPeriodMs) % 2 == 0;
                    }
                    break;

                default:
                    active = activated;
                    break;
            }

            if (active)
            {
                state.PressedTargets.Add(entry.Target);
                byte depthByte = (byte)Math.Round(Math.Clamp(entry.TriggerDepth, 0.1, 1.0) * 255.0);
                if (entry.Target == GamepadTarget.LeftTrigger)
                    maxLeftTrigger = Math.Max(maxLeftTrigger, depthByte);
                else if (entry.Target == GamepadTarget.RightTrigger)
                    maxRightTrigger = Math.Max(maxRightTrigger, depthByte);
            }
        }

        // Combos & Chords
        if (profile.Combos.Count > 0)
        {
            foreach (var comboTarget in _comboRunner.Evaluate(profile.Combos, pressedSet, nowMs))
            {
                state.PressedTargets.Add(comboTarget);
                if (comboTarget == GamepadTarget.LeftTrigger) maxLeftTrigger = Math.Max(maxLeftTrigger, (byte)255);
                if (comboTarget == GamepadTarget.RightTrigger) maxRightTrigger = Math.Max(maxRightTrigger, (byte)255);
            }
        }

        // Radial menu selection pulse
        if (_radialPulseTarget is GamepadTarget radialTarget && nowMs < _radialPulseUntilMs)
        {
            state.PressedTargets.Add(radialTarget);
            if (radialTarget == GamepadTarget.LeftTrigger) maxLeftTrigger = Math.Max(maxLeftTrigger, (byte)255);
            if (radialTarget == GamepadTarget.RightTrigger) maxRightTrigger = Math.Max(maxRightTrigger, (byte)255);
        }

        state.LeftTrigger = maxLeftTrigger;
        state.RightTrigger = maxRightTrigger;
        state.IsAdsActive = state.LeftTrigger > 0 && profile.MouseAim.AdsSensitivityEnabled;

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

        double targetLx = kbLx * leftDeflection;
        double targetLy = kbLy * leftDeflection;

        int rampMs = Math.Clamp(profile.StickKeyboard.RampUpMs, 0, 500);
        if (rampMs > 0)
        {
            double maxStep = (double)dtMs / rampMs;
            _rampedLeftX = MoveToward(_rampedLeftX, targetLx, maxStep);
            _rampedLeftY = MoveToward(_rampedLeftY, targetLy, maxStep);
            state.LeftStickX = _rampedLeftX;
            state.LeftStickY = _rampedLeftY;
        }
        else
        {
            _rampedLeftX = targetLx;
            _rampedLeftY = targetLy;
            state.LeftStickX = targetLx;
            state.LeftStickY = targetLy;
        }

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

        if (profile.MouseAim.Enabled && !_radialMenuOpen)
        {
            var (mx, my) = _mouseMapper.ComputeStick(profile.MouseAim, state.IsAdsActive);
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

        var (gyroX, gyroY) = ComputeActiveGyro(profile.Gyro, state.LeftTrigger > 0, pressedSet, nowMs);
        if (profile.Gyro.Output == GyroOutputMode.RightStick && (gyroX != 0 || gyroY != 0))
        {
            state.RightStickX = Math.Clamp(state.RightStickX + gyroX, -1.0, 1.0);
            state.RightStickY = Math.Clamp(state.RightStickY + gyroY, -1.0, 1.0);
        }

        return state;
    }

    private (double X, double Y) ComputeActiveGyro(
        GyroSettings gyro,
        bool leftTriggerHeld,
        IReadOnlySet<InputSource>? pressedSet,
        long nowMs)
    {
        if (!gyro.Enabled || nowMs - _latestGyroTickMs > 250)
            return (0.0, 0.0);

        bool active = gyro.Activation switch
        {
            GyroActivationMode.Always => true,
            GyroActivationMode.HoldLeftTrigger => leftTriggerHeld,
            GyroActivationMode.HoldCustomKey => pressedSet is not null && pressedSet.Contains(InputSource.FromKey(0xA4)),
            _ => false
        };

        return active ? HidGyroParser.ApplyGyroSettings(_latestGyroYaw, _latestGyroPitch, gyro) : (0.0, 0.0);
    }

    private static double MoveToward(double current, double target, double maxDelta)
    {
        if (Math.Abs(target - current) <= maxDelta)
            return target;
        return current + Math.CopySign(maxDelta, target - current);
    }

    private void UpdateFocusPauseState(RemapProfile profile)
    {
        if (!profile.FocusSettings.AutoPauseWhenUnfocused)
        {
            if (IsPausedByFocus)
            {
                IsPausedByFocus = false;
                _hooks.SetFocusSuspended(false);
                string resumed = $"Active ({ControllerTypeLabels.GetLabel(profile.ControllerType)}) — press {profile.ToggleHotkey.DisplayName} to stop.";
                LastStatusMessage = resumed;
                ActiveStateChanged?.Invoke(true, resumed);
            }
            return;
        }

        string? proc = Win32Input.GetForegroundProcessName();
        bool shouldBeActive = WindowFocusSettings.MatchesProcess(proc, profile.FocusSettings.TargetProcessNames);
        bool shouldPause = !shouldBeActive;

        if (shouldPause == IsPausedByFocus)
            return;

        IsPausedByFocus = shouldPause;
        _hooks.SetFocusSuspended(shouldPause);
        _mouseMapper.Reset();
        _kbmOutput.ReleaseAll();
        _physicalPad.SetRumble(0, 0);
        ResetDynamicBindingStates();

        string msg = shouldPause
            ? $"Paused — window '{proc ?? "Desktop"}' is not in target list."
            : $"Resumed — target window '{proc}' focused ({ControllerTypeLabels.GetLabel(profile.ControllerType)}).";
        LastStatusMessage = msg;
        ActiveStateChanged?.Invoke(true, msg);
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
