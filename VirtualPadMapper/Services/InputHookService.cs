using System.Collections.Concurrent;
using System.Diagnostics;
using System.Runtime.InteropServices;
using Microsoft.Win32;
using VirtualPadMapper.Models;
using VirtualPadMapper.Native;

namespace VirtualPadMapper.Services;

/// <summary>
/// Installs Windows low-level keyboard/mouse hooks, handles input suppression, raw mouse delta forwarding,
/// capture-next-input binding mode, and Ctrl+Alt+Del secure-desktop failsafe monitoring.
/// </summary>
public sealed class InputHookService : IDisposable
{
    private readonly Win32Input.LowLevelHookProc _keyboardProc;
    private readonly Win32Input.LowLevelHookProc _mouseProc;

    private IntPtr _keyboardHookId = IntPtr.Zero;
    private IntPtr _mouseHookId = IntPtr.Zero;

    private readonly ConcurrentDictionary<InputSource, byte> _pressedSources = new();
    private readonly ConcurrentDictionary<InputSource, long> _pulsedUntilTick = new();
    private readonly ConcurrentDictionary<int, byte> _pressedRawKeys = new();

    private volatile bool _isRemappingActive;
    private volatile bool _isSuspendedByFocus;
    private volatile bool _suppressMouseMove;
    private volatile HotkeyConfig _hotkey = new();
    private volatile StartHotkeyConfig _startHotkey = new();
    private volatile Dictionary<InputSource, bool> _suppressionMap = new();
    private volatile HashSet<int> _quickSwitchVirtualKeys = [];
    private readonly ConcurrentDictionary<int, byte> _quickSwitchDownKeys = new();
    private volatile string? _selectedKeyboardId;
    private volatile string? _selectedMouseId;
    private volatile string? _selectedHidGamepadId;

    private Action<InputSource>? _captureCallback;
    private long _captureStartedTickMs;
    private CaptureExcludeRect? _captureExcludeRect;
    private InputDeviceKind? _detectKind;
    private Action<string>? _detectCallback;
    private readonly object _captureLock = new();

    private const long MouseCaptureDebounceMs = 150;
    private sealed record CaptureExcludeRect(int Left, int Top, int Right, int Bottom);

    private System.Threading.Timer? _desktopWatchdog;
    private bool _sessionHooked;
    private bool _toggleLatch;
    private bool _startHotkeyLatch;
    private volatile bool _altTabPassthroughActive;

    public event Action<int, int>? RawMouseDeltaReceived;
    public event Action<ushort, ushort, byte[]>? RawHidReportReceived;
    public event Action? ToggleHotkeyTriggered;
    public event Action? StartHotkeyTriggered;
    public event Action<int>? QuickSwitchHotkeyTriggered;
    public event Action<string>? EmergencyStopTriggered;

    public InputHookService()
    {
        // Keep delegate references alive as instance fields so GC never collects hook callbacks.
        _keyboardProc = KeyboardHookCallback;
        _mouseProc = MouseHookCallback;
    }

    public IReadOnlyCollection<InputSource> GetPressedSourcesSnapshot()
    {
        if (_isSuspendedByFocus)
            return [];

        long now = Environment.TickCount64;
        var result = new HashSet<InputSource>(_pressedSources.Keys);

        foreach (var kvp in _pulsedUntilTick)
        {
            if (now < kvp.Value)
                result.Add(kvp.Key);
            else
                _pulsedUntilTick.TryRemove(kvp.Key, out _);
        }

        return result.ToArray();
    }

    public bool IsKeyPressed(int virtualKeyCode) => !_isSuspendedByFocus && _pressedRawKeys.ContainsKey(virtualKeyCode);

    public void SetFocusSuspended(bool suspended)
    {
        if (_isSuspendedByFocus == suspended)
            return;

        _isSuspendedByFocus = suspended;
        if (suspended)
        {
            _pressedSources.Clear();
            _pulsedUntilTick.Clear();
            _pressedRawKeys.Clear();
        }
    }

    public void StartRemapping(RemapProfile profile)
    {
        UpdateProfileConfig(profile);
        _pressedSources.Clear();
        _pulsedUntilTick.Clear();
        _pressedRawKeys.Clear();
        _quickSwitchDownKeys.Clear();
        _toggleLatch = false;
        _startHotkeyLatch = false;
        _altTabPassthroughActive = false;
        _isSuspendedByFocus = false;
        _isRemappingActive = true;

        EnsureHooksInstalled();
        StartFailsafeMonitoring();
    }

    public void UpdateProfileConfig(RemapProfile profile)
    {
        var map = new Dictionary<InputSource, bool>();
        if (profile.Direction == RemapDirection.KeyboardMouseToVirtualPad)
        {
            foreach (var entry in profile.Mappings)
            {
                if (map.TryGetValue(entry.Source, out bool existing))
                    map[entry.Source] = existing || entry.SuppressOriginal;
                else
                    map[entry.Source] = entry.SuppressOriginal;
            }

            foreach (var combo in profile.Combos)
            {
                if (map.TryGetValue(combo.Trigger, out bool existing))
                    map[combo.Trigger] = existing || combo.SuppressOriginal;
                else
                    map[combo.Trigger] = combo.SuppressOriginal;
            }

            if (profile.RadialMenu.Enabled)
                map[profile.RadialMenu.Trigger] = true;
        }

        _suppressionMap = map;
        _suppressMouseMove = profile.Direction == RemapDirection.KeyboardMouseToVirtualPad && profile.MouseAim.Enabled;
        _hotkey = profile.ToggleHotkey;
        _startHotkey = profile.StartHotkey;
        _selectedKeyboardId = profile.Devices.SelectedKeyboardId;
        _selectedMouseId = profile.Devices.SelectedMouseId;
        _selectedHidGamepadId = profile.Devices.SelectedHidGamepadId;
    }

    public void StopRemapping()
    {
        _isRemappingActive = false;
        _isSuspendedByFocus = false;
        _toggleLatch = false;
        _startHotkeyLatch = false;
        _altTabPassthroughActive = false;
        _pressedSources.Clear();
        _pulsedUntilTick.Clear();
        _pressedRawKeys.Clear();
        _quickSwitchDownKeys.Clear();
        StopFailsafeMonitoring();

        // Keep hooks alive only if a UI capture is currently pending.
        lock (_captureLock)
        {
            if (_captureCallback is null)
                UninstallHooks();
        }
    }

    public void SetQuickSwitchSlots(IEnumerable<int> functionKeySlots)
    {
        var next = new HashSet<int>();
        foreach (int slot in functionKeySlots)
        {
            if (slot is >= 1 and <= 8)
                next.Add(0x6F + slot); // 0x70 = VK_F1 .. 0x77 = VK_F8
        }
        _quickSwitchVirtualKeys = next;
    }

    public void StartCapture(Action<InputSource> onCaptured)
    {
        lock (_captureLock)
        {
            _captureCallback = onCaptured;
            _captureStartedTickMs = Environment.TickCount64;
        }
        EnsureHooksInstalled();
    }

    public void CancelCapture()
    {
        lock (_captureLock)
        {
            _captureCallback = null;
            _captureExcludeRect = null;
        }
        if (!_isRemappingActive)
            UninstallHooks();
    }

    public void SetCaptureExcludeRect(int left, int top, int right, int bottom)
    {
        lock (_captureLock)
        {
            _captureExcludeRect = new CaptureExcludeRect(left, top, right, bottom);
        }
    }

    public void ClearCaptureExcludeRect()
    {
        lock (_captureLock)
        {
            _captureExcludeRect = null;
        }
    }

    public bool TryCompleteCapture(InputSource source)
    {
        Action<InputSource>? capture;
        lock (_captureLock)
        {
            if (_captureCallback is null)
                return false;

            capture = _captureCallback;
            _captureCallback = null;
            _captureExcludeRect = null;
        }

        if (!_isRemappingActive)
            UninstallHooks();

        capture.Invoke(source);
        return true;
    }

    public static bool ShouldIgnoreMouseCapture(
        int screenX,
        int screenY,
        long nowTickMs,
        long captureStartedTickMs,
        int? excludeLeft,
        int? excludeTop,
        int? excludeRight,
        int? excludeBottom)
    {
        if (nowTickMs - captureStartedTickMs < MouseCaptureDebounceMs)
            return true;

        if (excludeLeft.HasValue && excludeTop.HasValue && excludeRight.HasValue && excludeBottom.HasValue &&
            screenX >= excludeLeft.Value && screenX <= excludeRight.Value &&
            screenY >= excludeTop.Value && screenY <= excludeBottom.Value)
        {
            return true;
        }

        return false;
    }

    public void StartDeviceDetect(InputDeviceKind kind, Action<string> onDetected)
    {
        lock (_captureLock)
        {
            _detectKind = kind;
            _detectCallback = onDetected;
        }
    }

    public void CancelDeviceDetect()
    {
        lock (_captureLock)
        {
            _detectKind = null;
            _detectCallback = null;
        }
    }

    public void ProcessRawInputMessage(IntPtr lParam)
    {
        if (!Win32Input.TryReadRawInputEvent(lParam, out var packet) || packet is null)
            return;

        // Device auto-detect works even when remapping is inactive.
        Action<string>? detectCb = null;
        lock (_captureLock)
        {
            if (_detectCallback is not null && _detectKind is InputDeviceKind expectedKind)
            {
                bool kindMatches = expectedKind switch
                {
                    InputDeviceKind.Keyboard => packet.DeviceType == Win32Input.RIM_TYPEKEYBOARD,
                    InputDeviceKind.Mouse => packet.DeviceType == Win32Input.RIM_TYPEMOUSE,
                    InputDeviceKind.HidGamepad => packet.DeviceType == Win32Input.RIM_TYPEHID,
                    _ => false
                };

                if (kindMatches && !string.IsNullOrWhiteSpace(packet.DeviceId))
                {
                    detectCb = _detectCallback;
                    _detectCallback = null;
                    _detectKind = null;
                }
            }
        }

        if (detectCb is not null)
        {
            detectCb.Invoke(packet.DeviceId);
            return;
        }

        if (packet.DeviceType == Win32Input.RIM_TYPEKEYBOARD && packet.IsKeyDown && packet.VirtualKeyCode != 0)
        {
            if (TryCompleteCapture(InputSource.FromKey(packet.VirtualKeyCode)))
                return;
        }

        if (!_isRemappingActive &&
            packet.DeviceType == Win32Input.RIM_TYPEKEYBOARD)
        {
            bool capturePending;
            lock (_captureLock)
                capturePending = _captureCallback is not null;

            if (!capturePending)
            {
                if (_quickSwitchVirtualKeys.Contains(packet.VirtualKeyCode))
                {
                    if (packet.IsKeyDown)
                    {
                        if (_quickSwitchDownKeys.TryAdd(packet.VirtualKeyCode, 1))
                            QuickSwitchHotkeyTriggered?.Invoke(packet.VirtualKeyCode - 0x6F);
                    }
                    else
                    {
                        _quickSwitchDownKeys.TryRemove(packet.VirtualKeyCode, out _);
                    }
                    return;
                }

                var startCfg = _startHotkey;
                if (startCfg.Enabled)
                {
                    if (packet.IsKeyDown && IsHotkeyPressed(
                            packet.VirtualKeyCode,
                            startCfg.VirtualKeyCode,
                            startCfg.RequireCtrl,
                            startCfg.RequireAlt,
                            startCfg.RequireShift))
                    {
                        if (!_startHotkeyLatch)
                        {
                            _startHotkeyLatch = true;
                            StartHotkeyTriggered?.Invoke();
                        }
                        return;
                    }
                    else if (!packet.IsKeyDown && packet.VirtualKeyCode == startCfg.VirtualKeyCode)
                    {
                        _startHotkeyLatch = false;
                    }
                }
            }
        }

        if (!_isRemappingActive || _isSuspendedByFocus)
            return;

        if (packet.DeviceType == Win32Input.RIM_TYPEMOUSE)
        {
            if (!DeviceSelectionSettings.MatchesDevice(_selectedMouseId, packet.DeviceId))
                return;

            if (packet.IsRelativeMouseMove && (packet.MouseDx != 0 || packet.MouseDy != 0))
                RawMouseDeltaReceived?.Invoke(packet.MouseDx, packet.MouseDy);

            if (!string.IsNullOrWhiteSpace(_selectedMouseId))
                ApplyRawMouseButtons(packet.MouseButtonFlags, packet.MouseWheelDelta);
            return;
        }

        if (packet.DeviceType == Win32Input.RIM_TYPEKEYBOARD)
        {
            if (!string.IsNullOrWhiteSpace(_selectedKeyboardId) &&
                DeviceSelectionSettings.MatchesDevice(_selectedKeyboardId, packet.DeviceId))
            {
                if (packet.IsKeyDown) _pressedRawKeys[packet.VirtualKeyCode] = 1;
                else _pressedRawKeys.TryRemove(packet.VirtualKeyCode, out _);

                var source = InputSource.FromKey(packet.VirtualKeyCode);
                if (packet.IsKeyDown) _pressedSources[source] = 1;
                else _pressedSources.TryRemove(source, out _);
            }
            return;
        }

        if (packet.DeviceType == Win32Input.RIM_TYPEHID &&
            DeviceSelectionSettings.MatchesDevice(_selectedHidGamepadId, packet.DeviceId))
        {
            RawHidReportReceived?.Invoke(packet.HidVendorId, packet.HidProductId, packet.HidReport);
        }
    }

    private void ApplyRawMouseButtons(ushort flags, short wheelDelta)
    {
        UpdateRawMouseButton(flags, Win32Input.RI_MOUSE_LEFT_BUTTON_DOWN, Win32Input.RI_MOUSE_LEFT_BUTTON_UP, MouseButtonKind.Left);
        UpdateRawMouseButton(flags, Win32Input.RI_MOUSE_RIGHT_BUTTON_DOWN, Win32Input.RI_MOUSE_RIGHT_BUTTON_UP, MouseButtonKind.Right);
        UpdateRawMouseButton(flags, Win32Input.RI_MOUSE_MIDDLE_BUTTON_DOWN, Win32Input.RI_MOUSE_MIDDLE_BUTTON_UP, MouseButtonKind.Middle);
        UpdateRawMouseButton(flags, Win32Input.RI_MOUSE_BUTTON_4_DOWN, Win32Input.RI_MOUSE_BUTTON_4_UP, MouseButtonKind.XButton1);
        UpdateRawMouseButton(flags, Win32Input.RI_MOUSE_BUTTON_5_DOWN, Win32Input.RI_MOUSE_BUTTON_5_UP, MouseButtonKind.XButton2);

        if ((flags & Win32Input.RI_MOUSE_WHEEL) != 0 && wheelDelta != 0)
        {
            var wheelSource = InputSource.FromMouse(wheelDelta > 0 ? MouseButtonKind.WheelUp : MouseButtonKind.WheelDown);
            _pulsedUntilTick[wheelSource] = Environment.TickCount64 + 55;
        }
    }

    private void UpdateRawMouseButton(ushort flags, ushort downFlag, ushort upFlag, MouseButtonKind button)
    {
        var source = InputSource.FromMouse(button);
        if ((flags & downFlag) != 0)
            _pressedSources[source] = 1;
        else if ((flags & upFlag) != 0)
            _pressedSources.TryRemove(source, out _);
    }

    private void EnsureHooksInstalled()
    {
        IntPtr moduleHandle = Win32Input.GetModuleHandle(null);

        if (_keyboardHookId == IntPtr.Zero)
        {
            _keyboardHookId = Win32Input.SetWindowsHookEx(Win32Input.WH_KEYBOARD_LL, _keyboardProc, moduleHandle, 0);
            if (_keyboardHookId == IntPtr.Zero)
                _keyboardHookId = Win32Input.SetWindowsHookEx(Win32Input.WH_KEYBOARD_LL, _keyboardProc, IntPtr.Zero, 0);
        }

        if (_mouseHookId == IntPtr.Zero)
        {
            _mouseHookId = Win32Input.SetWindowsHookEx(Win32Input.WH_MOUSE_LL, _mouseProc, moduleHandle, 0);
            if (_mouseHookId == IntPtr.Zero)
                _mouseHookId = Win32Input.SetWindowsHookEx(Win32Input.WH_MOUSE_LL, _mouseProc, IntPtr.Zero, 0);
        }
    }

    private void UninstallHooks()
    {
        if (_keyboardHookId != IntPtr.Zero)
        {
            Win32Input.UnhookWindowsHookEx(_keyboardHookId);
            _keyboardHookId = IntPtr.Zero;
        }

        if (_mouseHookId != IntPtr.Zero)
        {
            Win32Input.UnhookWindowsHookEx(_mouseHookId);
            _mouseHookId = IntPtr.Zero;
        }
    }

    private void StartFailsafeMonitoring()
    {
        if (!_sessionHooked)
        {
            SystemEvents.SessionSwitch += OnSessionSwitch;
            _sessionHooked = true;
        }

        _desktopWatchdog?.Dispose();
        _desktopWatchdog = new System.Threading.Timer(_ =>
        {
            if (!_isRemappingActive || !_hotkey.AutoDisableOnDesktopSwitch)
                return;

            if (!Win32Input.IsOnDefaultInputDesktop())
                EmergencyStopTriggered?.Invoke("Secure Desktop / Ctrl+Alt+Del detected — virtual controller stopped.");
        }, null, 150, 150);
    }

    private void StopFailsafeMonitoring()
    {
        _desktopWatchdog?.Dispose();
        _desktopWatchdog = null;

        if (_sessionHooked)
        {
            SystemEvents.SessionSwitch -= OnSessionSwitch;
            _sessionHooked = false;
        }
    }

    private void OnSessionSwitch(object? sender, SessionSwitchEventArgs e)
    {
        if (!_isRemappingActive || !_hotkey.AutoDisableOnDesktopSwitch)
            return;

        if (e.Reason is SessionSwitchReason.SessionLock
            or SessionSwitchReason.ConsoleDisconnect
            or SessionSwitchReason.RemoteDisconnect)
        {
            EmergencyStopTriggered?.Invoke($"Windows session switch ({e.Reason}) — virtual controller stopped.");
        }
    }

    private IntPtr KeyboardHookCallback(int nCode, IntPtr wParam, IntPtr lParam)
    {
        if (nCode >= 0)
        {
            var hookStruct = Marshal.PtrToStructure<Win32Input.KBDLLHOOKSTRUCT>(lParam);
            if ((hookStruct.flags & Win32Input.LLKHF_INJECTED) == 0)
            {
                int msg = wParam.ToInt32();
                bool isDown = msg is Win32Input.WM_KEYDOWN or Win32Input.WM_SYSKEYDOWN;
                bool isUp = msg is Win32Input.WM_KEYUP or Win32Input.WM_SYSKEYUP;
                int vk = (int)hookStruct.vkCode;

                if (isDown && TryCompleteCapture(InputSource.FromKey(vk)))
                    return (IntPtr)1;

                if (_isRemappingActive)
                {
                    if (isDown) _pressedRawKeys[vk] = 1;
                    else if (isUp) _pressedRawKeys.TryRemove(vk, out _);

                    // Always evaluate toggle hotkey first and never suppress it.
                    if (isDown && IsToggleHotkeyPressed(vk))
                    {
                        if (!_toggleLatch)
                        {
                            _toggleLatch = true;
                            ToggleHotkeyTriggered?.Invoke();
                        }
                        return Win32Input.CallNextHookEx(_keyboardHookId, nCode, wParam, lParam);
                    }

                    if (isUp && vk == _hotkey.VirtualKeyCode)
                        _toggleLatch = false;

                    if (_isSuspendedByFocus)
                        return Win32Input.CallNextHookEx(_keyboardHookId, nCode, wParam, lParam);

                    if (_quickSwitchVirtualKeys.Contains(vk))
                    {
                        if (isDown)
                        {
                            if (_quickSwitchDownKeys.TryAdd(vk, 1))
                                QuickSwitchHotkeyTriggered?.Invoke(vk - 0x6F);
                            return (IntPtr)1;
                        }
                        if (isUp)
                        {
                            _quickSwitchDownKeys.TryRemove(vk, out _);
                            return (IntPtr)1;
                        }
                    }

                    if (_hotkey.AllowAltTab && vk == Win32Input.VK_TAB)
                    {
                        var tabSource = InputSource.FromKey(Win32Input.VK_TAB);
                        if (isDown && IsAltDown(hookStruct.flags))
                        {
                            _altTabPassthroughActive = true;
                            _pressedSources.TryRemove(tabSource, out _);
                            return Win32Input.CallNextHookEx(_keyboardHookId, nCode, wParam, lParam);
                        }

                        if (isUp && _altTabPassthroughActive)
                        {
                            _altTabPassthroughActive = false;
                            _pressedSources.TryRemove(tabSource, out _);
                            return Win32Input.CallNextHookEx(_keyboardHookId, nCode, wParam, lParam);
                        }
                    }

                    var source = InputSource.FromKey(vk);
                    // Only track via LL hook when listening to all keyboards; specific keyboard is tracked via WM_INPUT.
                    if (string.IsNullOrWhiteSpace(_selectedKeyboardId))
                    {
                        if (isDown) _pressedSources[source] = 1;
                        else if (isUp) _pressedSources.TryRemove(source, out _);
                    }

                    if (_suppressionMap.TryGetValue(source, out bool suppress) && suppress)
                        return (IntPtr)1;
                }
            }
        }

        return Win32Input.CallNextHookEx(_keyboardHookId, nCode, wParam, lParam);
    }

    private IntPtr MouseHookCallback(int nCode, IntPtr wParam, IntPtr lParam)
    {
        if (nCode >= 0)
        {
            var hookStruct = Marshal.PtrToStructure<Win32Input.MSLLHOOKSTRUCT>(lParam);
            if ((hookStruct.flags & Win32Input.LLMHF_INJECTED) == 0)
            {
                int msg = wParam.ToInt32();

                if (msg == Win32Input.WM_MOUSEMOVE)
                {
                    if (_isRemappingActive && !_isSuspendedByFocus && _suppressMouseMove)
                        return (IntPtr)1;

                    return Win32Input.CallNextHookEx(_mouseHookId, nCode, wParam, lParam);
                }

                if (msg == Win32Input.WM_MOUSEWHEEL)
                {
                    short wheelDelta = (short)((hookStruct.mouseData >> 16) & 0xFFFF);
                    if (wheelDelta != 0)
                    {
                        var wheelButton = wheelDelta > 0 ? MouseButtonKind.WheelUp : MouseButtonKind.WheelDown;
                        if (!ShouldIgnoreCurrentMouseCapture(hookStruct.pt.x, hookStruct.pt.y) &&
                            TryCompleteCapture(InputSource.FromMouse(wheelButton)))
                        {
                            return (IntPtr)1;
                        }

                        if (_isRemappingActive && !_isSuspendedByFocus)
                        {
                            var source = InputSource.FromMouse(wheelButton);
                            if (string.IsNullOrWhiteSpace(_selectedMouseId))
                                _pulsedUntilTick[source] = Environment.TickCount64 + 55;
                            if (_suppressionMap.TryGetValue(source, out bool suppress) && suppress)
                                return (IntPtr)1;
                        }
                    }

                    return Win32Input.CallNextHookEx(_mouseHookId, nCode, wParam, lParam);
                }

                if (TryParseMouseButton(msg, hookStruct.mouseData, out var button, out bool isDown))
                {
                    if (isDown &&
                        !ShouldIgnoreCurrentMouseCapture(hookStruct.pt.x, hookStruct.pt.y) &&
                        TryCompleteCapture(InputSource.FromMouse(button)))
                    {
                        return (IntPtr)1;
                    }

                    if (_isRemappingActive && !_isSuspendedByFocus)
                    {
                        var source = InputSource.FromMouse(button);
                        if (string.IsNullOrWhiteSpace(_selectedMouseId))
                        {
                            if (isDown) _pressedSources[source] = 1;
                            else _pressedSources.TryRemove(source, out _);
                        }

                        if (_suppressionMap.TryGetValue(source, out bool suppress) && suppress)
                            return (IntPtr)1;
                    }
                }
            }
        }

        return Win32Input.CallNextHookEx(_mouseHookId, nCode, wParam, lParam);
    }

    private bool ShouldIgnoreCurrentMouseCapture(int screenX, int screenY)
    {
        long startedTick;
        CaptureExcludeRect? rect;
        lock (_captureLock)
        {
            if (_captureCallback is null)
                return true;
            startedTick = _captureStartedTickMs;
            rect = _captureExcludeRect;
        }

        return ShouldIgnoreMouseCapture(
            screenX,
            screenY,
            Environment.TickCount64,
            startedTick,
            rect?.Left,
            rect?.Top,
            rect?.Right,
            rect?.Bottom);
    }

    private static bool IsAltDown(uint flags) =>
        (flags & Win32Input.LLKHF_ALTDOWN) != 0 ||
        Win32Input.IsKeyDownAsync(Win32Input.VK_MENU) ||
        Win32Input.IsKeyDownAsync(Win32Input.VK_LMENU) ||
        Win32Input.IsKeyDownAsync(Win32Input.VK_RMENU);

    private bool IsToggleHotkeyPressed(int currentVk)
    {
        var cfg = _hotkey;
        return IsHotkeyPressed(currentVk, cfg.VirtualKeyCode, cfg.RequireCtrl, cfg.RequireAlt, cfg.RequireShift);
    }

    private static bool IsHotkeyPressed(int currentVk, int targetVk, bool reqCtrl, bool reqAlt, bool reqShift)
    {
        if (currentVk != targetVk)
            return false;

        bool ctrlDown = !reqCtrl ||
                        Win32Input.IsKeyDownAsync(Win32Input.VK_CONTROL) ||
                        Win32Input.IsKeyDownAsync(Win32Input.VK_LCONTROL) ||
                        Win32Input.IsKeyDownAsync(Win32Input.VK_RCONTROL);

        bool altDown = !reqAlt ||
                       Win32Input.IsKeyDownAsync(Win32Input.VK_MENU) ||
                       Win32Input.IsKeyDownAsync(Win32Input.VK_LMENU) ||
                       Win32Input.IsKeyDownAsync(Win32Input.VK_RMENU);

        bool shiftDown = !reqShift ||
                         Win32Input.IsKeyDownAsync(Win32Input.VK_SHIFT) ||
                         Win32Input.IsKeyDownAsync(Win32Input.VK_LSHIFT) ||
                         Win32Input.IsKeyDownAsync(Win32Input.VK_RSHIFT);

        return MatchesHotkey(currentVk, targetVk, reqCtrl, reqAlt, reqShift, ctrlDown, altDown, shiftDown);
    }

    public static bool MatchesHotkey(
        int currentVk,
        int targetVk,
        bool reqCtrl,
        bool reqAlt,
        bool reqShift,
        bool ctrlDown,
        bool altDown,
        bool shiftDown)
    {
        return currentVk == targetVk &&
               (!reqCtrl || ctrlDown) &&
               (!reqAlt || altDown) &&
               (!reqShift || shiftDown);
    }

    private static bool TryParseMouseButton(int msg, uint mouseData, out MouseButtonKind button, out bool isDown)
    {
        switch (msg)
        {
            case Win32Input.WM_LBUTTONDOWN:
                button = MouseButtonKind.Left; isDown = true; return true;
            case Win32Input.WM_LBUTTONUP:
                button = MouseButtonKind.Left; isDown = false; return true;
            case Win32Input.WM_RBUTTONDOWN:
                button = MouseButtonKind.Right; isDown = true; return true;
            case Win32Input.WM_RBUTTONUP:
                button = MouseButtonKind.Right; isDown = false; return true;
            case Win32Input.WM_MBUTTONDOWN:
                button = MouseButtonKind.Middle; isDown = true; return true;
            case Win32Input.WM_MBUTTONUP:
                button = MouseButtonKind.Middle; isDown = false; return true;
            case Win32Input.WM_XBUTTONDOWN:
                button = ((mouseData >> 16) & 0xFFFF) == 1 ? MouseButtonKind.XButton1 : MouseButtonKind.XButton2;
                isDown = true; return true;
            case Win32Input.WM_XBUTTONUP:
                button = ((mouseData >> 16) & 0xFFFF) == 1 ? MouseButtonKind.XButton1 : MouseButtonKind.XButton2;
                isDown = false; return true;
            default:
                button = MouseButtonKind.None; isDown = false; return false;
        }
    }

    public void Dispose()
    {
        StopRemapping();
        UninstallHooks();
    }
}
