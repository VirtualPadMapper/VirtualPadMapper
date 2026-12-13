using System.Collections.Concurrent;
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace VirtualPadMapper.Native;

/// <summary>
/// Win32 P/Invoke definitions for low-level input hooks, Raw Input mouse deltas, and secure desktop detection.
/// </summary>
internal static class Win32Input
{
    public const int WH_KEYBOARD_LL = 13;
    public const int WH_MOUSE_LL = 14;

    public const int WM_KEYDOWN = 0x0100;
    public const int WM_KEYUP = 0x0101;
    public const int WM_SYSKEYDOWN = 0x0104;
    public const int WM_SYSKEYUP = 0x0105;

    public const int WM_MOUSEMOVE = 0x0200;
    public const int WM_LBUTTONDOWN = 0x0201;
    public const int WM_LBUTTONUP = 0x0202;
    public const int WM_RBUTTONDOWN = 0x0204;
    public const int WM_RBUTTONUP = 0x0205;
    public const int WM_MBUTTONDOWN = 0x0207;
    public const int WM_MBUTTONUP = 0x0208;
    public const int WM_XBUTTONDOWN = 0x020B;
    public const int WM_XBUTTONUP = 0x020C;
    public const int WM_MOUSEWHEEL = 0x020A;

    public const int WM_INPUT = 0x00FF;

    public const uint LLKHF_INJECTED = 0x00000010;
    public const uint LLKHF_ALTDOWN = 0x00000020;
    public const uint LLMHF_INJECTED = 0x00000001;

    public const int VK_TAB = 0x09;
    public const int VK_CONTROL = 0x11;
    public const int VK_LCONTROL = 0xA2;
    public const int VK_RCONTROL = 0xA3;
    public const int VK_MENU = 0x12; // Alt
    public const int VK_LMENU = 0xA4;
    public const int VK_RMENU = 0xA5;
    public const int VK_SHIFT = 0x10;
    public const int VK_LSHIFT = 0xA0;
    public const int VK_RSHIFT = 0xA1;

    // Raw Input constants
    public const ushort HID_USAGE_PAGE_GENERIC = 0x01;
    public const ushort HID_USAGE_GENERIC_MOUSE = 0x02;
    public const ushort HID_USAGE_GENERIC_JOYSTICK = 0x04;
    public const ushort HID_USAGE_GENERIC_GAMEPAD = 0x05;
    public const ushort HID_USAGE_GENERIC_KEYBOARD = 0x06;
    public const uint RIDEV_INPUTSINK = 0x00000100;
    public const uint RID_INPUT = 0x10000003;
    public const uint RIM_TYPEMOUSE = 0;
    public const uint RIM_TYPEKEYBOARD = 1;
    public const uint RIM_TYPEHID = 2;
    public const uint RIDI_DEVICENAME = 0x20000007;
    public const uint RIDI_DEVICEINFO = 0x2000000B;
    public const ushort MOUSE_MOVE_ABSOLUTE = 0x01;

    public const ushort RI_KEY_BREAK = 0x01;
    public const ushort RI_KEY_E0 = 0x02;

    public const ushort RI_MOUSE_LEFT_BUTTON_DOWN = 0x0001;
    public const ushort RI_MOUSE_LEFT_BUTTON_UP = 0x0002;
    public const ushort RI_MOUSE_RIGHT_BUTTON_DOWN = 0x0004;
    public const ushort RI_MOUSE_RIGHT_BUTTON_UP = 0x0008;
    public const ushort RI_MOUSE_MIDDLE_BUTTON_DOWN = 0x0010;
    public const ushort RI_MOUSE_MIDDLE_BUTTON_UP = 0x0020;
    public const ushort RI_MOUSE_BUTTON_4_DOWN = 0x0040;
    public const ushort RI_MOUSE_BUTTON_4_UP = 0x0080;
    public const ushort RI_MOUSE_BUTTON_5_DOWN = 0x0100;
    public const ushort RI_MOUSE_BUTTON_5_UP = 0x0200;
    public const ushort RI_MOUSE_WHEEL = 0x0400;

    // Desktop & Overlay constants
    public const uint DESKTOP_READOBJECTS = 0x0001;
    public const int UOI_NAME = 2;
    public const int GWL_EXSTYLE = -20;
    public const int WS_EX_TRANSPARENT = 0x00000020;
    public const int WS_EX_TOOLWINDOW = 0x00000080;
    public const int WS_EX_NOACTIVATE = 0x08000000;

    public delegate IntPtr LowLevelHookProc(int nCode, IntPtr wParam, IntPtr lParam);

    [StructLayout(LayoutKind.Sequential)]
    public struct POINT
    {
        public int x;
        public int y;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct KBDLLHOOKSTRUCT
    {
        public uint vkCode;
        public uint scanCode;
        public uint flags;
        public uint time;
        public UIntPtr dwExtraInfo;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct MSLLHOOKSTRUCT
    {
        public POINT pt;
        public uint mouseData;
        public uint flags;
        public uint time;
        public UIntPtr dwExtraInfo;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct RAWINPUTDEVICE
    {
        public ushort usUsagePage;
        public ushort usUsage;
        public uint dwFlags;
        public IntPtr hwndTarget;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct RAWINPUTHEADER
    {
        public uint dwType;
        public uint dwSize;
        public IntPtr hDevice;
        public IntPtr wParam;
    }

    [StructLayout(LayoutKind.Explicit)]
    public struct RAWMOUSE
    {
        [FieldOffset(0)] public ushort usFlags;
        [FieldOffset(4)] public uint ulButtons;
        [FieldOffset(4)] public ushort usButtonFlags;
        [FieldOffset(6)] public ushort usButtonData;
        [FieldOffset(8)] public uint ulRawButtons;
        [FieldOffset(12)] public int lLastX;
        [FieldOffset(16)] public int lLastY;
        [FieldOffset(20)] public uint ulExtraInformation;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct RAWKEYBOARD
    {
        public ushort MakeCode;
        public ushort Flags;
        public ushort Reserved;
        public ushort VKey;
        public uint Message;
        public uint ExtraInformation;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct RAWINPUTDEVICELIST
    {
        public IntPtr hDevice;
        public uint dwType;
    }

    public sealed class RawInputPacket
    {
        public uint DeviceType { get; init; }
        public IntPtr DeviceHandle { get; init; }
        public string DeviceId { get; init; } = string.Empty;
        public int MouseDx { get; init; }
        public int MouseDy { get; init; }
        public bool IsRelativeMouseMove { get; init; }
        public ushort MouseButtonFlags { get; init; }
        public short MouseWheelDelta { get; init; }
        public int VirtualKeyCode { get; init; }
        public bool IsKeyDown { get; init; }
        public ushort HidVendorId { get; init; }
        public ushort HidProductId { get; init; }
        public byte[] HidReport { get; init; } = [];
    }

    private static readonly ConcurrentDictionary<IntPtr, string> DeviceNameCache = new();

    [DllImport("user32.dll", CharSet = CharSet.Auto, SetLastError = true)]
    public static extern IntPtr SetWindowsHookEx(int idHook, LowLevelHookProc lpfn, IntPtr hMod, uint dwThreadId);

    [DllImport("user32.dll", CharSet = CharSet.Auto, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool UnhookWindowsHookEx(IntPtr hhk);

    [DllImport("user32.dll", CharSet = CharSet.Auto, SetLastError = true)]
    public static extern IntPtr CallNextHookEx(IntPtr hhk, int nCode, IntPtr wParam, IntPtr lParam);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    public static extern IntPtr GetModuleHandle(string? lpModuleName);

    [DllImport("user32.dll")]
    public static extern short GetAsyncKeyState(int vKey);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool RegisterRawInputDevices(
        [In] RAWINPUTDEVICE[] pRawInputDevices,
        uint uiNumDevices,
        uint cbSize);

    [DllImport("user32.dll", SetLastError = true)]
    public static extern uint GetRawInputData(
        IntPtr hRawInput,
        uint uiCommand,
        IntPtr pData,
        ref uint pcbSize,
        uint cbSizeHeader);

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    public static extern uint GetRawInputDeviceInfo(
        IntPtr hDevice,
        uint uiCommand,
        IntPtr pData,
        ref uint pcbSize);

    [DllImport("user32.dll", SetLastError = true)]
    public static extern uint GetRawInputDeviceList(
        IntPtr pRawInputDeviceList,
        ref uint puiNumDevices,
        uint cbSize);

    [DllImport("user32.dll", SetLastError = true)]
    public static extern IntPtr OpenInputDesktop(uint dwFlags, [MarshalAs(UnmanagedType.Bool)] bool fInherit, uint dwDesiredAccess);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool CloseDesktop(IntPtr hDesktop);

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool GetUserObjectInformation(
        IntPtr hObj,
        int nIndex,
        IntPtr pvInfo,
        uint nLength,
        out uint lpnLengthNeeded);

    [DllImport("user32.dll")]
    public static extern IntPtr GetForegroundWindow();

    [DllImport("user32.dll", SetLastError = true)]
    public static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern int GetWindowLong(IntPtr hWnd, int nIndex);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern int SetWindowLong(IntPtr hWnd, int nIndex, int dwNewLong);

    public static string? GetForegroundProcessName()
    {
        try
        {
            IntPtr hwnd = GetForegroundWindow();
            if (hwnd == IntPtr.Zero)
                return null;

            _ = GetWindowThreadProcessId(hwnd, out uint pid);
            if (pid == 0)
                return null;

            using var proc = Process.GetProcessById((int)pid);
            return proc.ProcessName;
        }
        catch
        {
            return null;
        }
    }

    public static void MakeWindowClickThrough(IntPtr hwnd)
    {
        int style = GetWindowLong(hwnd, GWL_EXSTYLE);
        SetWindowLong(hwnd, GWL_EXSTYLE, style | WS_EX_TRANSPARENT | WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE);
    }

    public static bool IsKeyDownAsync(int vk) => (GetAsyncKeyState(vk) & 0x8000) != 0;

    public static bool RegisterMouseRawInput(IntPtr hwnd)
    {
        var devices = new[]
        {
            new RAWINPUTDEVICE
            {
                usUsagePage = HID_USAGE_PAGE_GENERIC,
                usUsage = HID_USAGE_GENERIC_MOUSE,
                dwFlags = RIDEV_INPUTSINK,
                hwndTarget = hwnd
            }
        };
        return RegisterRawInputDevices(devices, (uint)devices.Length, (uint)Marshal.SizeOf<RAWINPUTDEVICE>());
    }

    public static bool RegisterKeyboardRawInput(IntPtr hwnd)
    {
        var devices = new[]
        {
            new RAWINPUTDEVICE
            {
                usUsagePage = HID_USAGE_PAGE_GENERIC,
                usUsage = HID_USAGE_GENERIC_KEYBOARD,
                dwFlags = RIDEV_INPUTSINK,
                hwndTarget = hwnd
            }
        };
        return RegisterRawInputDevices(devices, (uint)devices.Length, (uint)Marshal.SizeOf<RAWINPUTDEVICE>());
    }

    public static string GetDeviceNameByHandle(IntPtr hDevice)
    {
        if (hDevice == IntPtr.Zero)
            return string.Empty;

        if (DeviceNameCache.TryGetValue(hDevice, out string? cached))
            return cached;

        uint charCount = 0;
        _ = GetRawInputDeviceInfo(hDevice, RIDI_DEVICENAME, IntPtr.Zero, ref charCount);
        if (charCount == 0)
            return string.Empty;

        IntPtr buf = Marshal.AllocHGlobal((int)(charCount * 2 + 4));
        try
        {
            if (GetRawInputDeviceInfo(hDevice, RIDI_DEVICENAME, buf, ref charCount) == unchecked((uint)-1))
                return string.Empty;

            string name = Marshal.PtrToStringUni(buf) ?? string.Empty;
            if (!string.IsNullOrEmpty(name))
                DeviceNameCache[hDevice] = name;
            return name;
        }
        finally
        {
            Marshal.FreeHGlobal(buf);
        }
    }

    public static List<(IntPtr Handle, uint DeviceType, string DeviceId, ushort UsagePage, ushort Usage)> EnumerateRawInputDevices()
    {
        var list = new List<(IntPtr, uint, string, ushort, ushort)>();
        uint numDevices = 0;
        uint structSize = (uint)Marshal.SizeOf<RAWINPUTDEVICELIST>();

        if (GetRawInputDeviceList(IntPtr.Zero, ref numDevices, structSize) != 0 || numDevices == 0)
            return list;

        IntPtr buf = Marshal.AllocHGlobal((int)(numDevices * structSize));
        try
        {
            if (GetRawInputDeviceList(buf, ref numDevices, structSize) == unchecked((uint)-1))
                return list;

            for (int i = 0; i < numDevices; i++)
            {
                var item = Marshal.PtrToStructure<RAWINPUTDEVICELIST>(IntPtr.Add(buf, (int)(i * structSize)));
                string id = GetDeviceNameByHandle(item.hDevice);
                if (string.IsNullOrWhiteSpace(id))
                    continue;

                ushort usagePage = 0;
                ushort usage = 0;
                if (item.dwType == RIM_TYPEHID)
                {
                    uint infoSize = 32;
                    IntPtr infoBuf = Marshal.AllocHGlobal((int)infoSize);
                    try
                    {
                        Marshal.WriteInt32(infoBuf, 0, (int)infoSize);
                        if (GetRawInputDeviceInfo(item.hDevice, RIDI_DEVICEINFO, infoBuf, ref infoSize) != unchecked((uint)-1))
                        {
                            usagePage = (ushort)Marshal.ReadInt16(infoBuf, 20);
                            usage = (ushort)Marshal.ReadInt16(infoBuf, 22);
                        }
                    }
                    finally
                    {
                        Marshal.FreeHGlobal(infoBuf);
                    }
                }

                list.Add((item.hDevice, item.dwType, id, usagePage, usage));
            }
        }
        finally
        {
            Marshal.FreeHGlobal(buf);
        }

        return list;
    }

    public static bool TryReadRawInputEvent(IntPtr lParam, out RawInputPacket? packet)
    {
        packet = null;
        uint size = 0;
        uint headerSize = (uint)Marshal.SizeOf<RAWINPUTHEADER>();
        if (GetRawInputData(lParam, RID_INPUT, IntPtr.Zero, ref size, headerSize) != 0 || size < headerSize)
            return false;

        IntPtr buffer = Marshal.AllocHGlobal((int)size);
        try
        {
            if (GetRawInputData(lParam, RID_INPUT, buffer, ref size, headerSize) != size)
                return false;

            var header = Marshal.PtrToStructure<RAWINPUTHEADER>(buffer);
            if (header.hDevice == IntPtr.Zero)
                return false;

            string deviceId = GetDeviceNameByHandle(header.hDevice);

            if (header.dwType == RIM_TYPEMOUSE && size >= headerSize + Marshal.SizeOf<RAWMOUSE>())
            {
                var mouse = Marshal.PtrToStructure<RAWMOUSE>(IntPtr.Add(buffer, (int)headerSize));
                bool isRelative = (mouse.usFlags & MOUSE_MOVE_ABSOLUTE) == 0;
                packet = new RawInputPacket
                {
                    DeviceType = RIM_TYPEMOUSE,
                    DeviceHandle = header.hDevice,
                    DeviceId = deviceId,
                    MouseDx = isRelative ? mouse.lLastX : 0,
                    MouseDy = isRelative ? mouse.lLastY : 0,
                    IsRelativeMouseMove = isRelative,
                    MouseButtonFlags = mouse.usButtonFlags,
                    MouseWheelDelta = (short)mouse.usButtonData
                };
                return true;
            }

            if (header.dwType == RIM_TYPEKEYBOARD && size >= headerSize + Marshal.SizeOf<RAWKEYBOARD>())
            {
                var kb = Marshal.PtrToStructure<RAWKEYBOARD>(IntPtr.Add(buffer, (int)headerSize));
                if (kb.VKey == 0xFF || kb.VKey == 0)
                    return false;

                int normalizedVk = NormalizeRawVirtualKey(kb.VKey, kb.MakeCode, kb.Flags);
                bool isDown = (kb.Flags & RI_KEY_BREAK) == 0;
                packet = new RawInputPacket
                {
                    DeviceType = RIM_TYPEKEYBOARD,
                    DeviceHandle = header.hDevice,
                    DeviceId = deviceId,
                    VirtualKeyCode = normalizedVk,
                    IsKeyDown = isDown
                };
                return true;
            }

            if (header.dwType == RIM_TYPEHID && size >= headerSize + 8)
            {
                uint dwSizeHid = (uint)Marshal.ReadInt32(buffer, (int)headerSize);
                uint dwCount = (uint)Marshal.ReadInt32(buffer, (int)headerSize + 4);
                if (dwSizeHid == 0 || dwCount == 0 || size < headerSize + 8 + dwSizeHid)
                    return false;

                byte[] report = new byte[dwSizeHid];
                Marshal.Copy(IntPtr.Add(buffer, (int)headerSize + 8), report, 0, (int)dwSizeHid);

                ushort vid = 0;
                ushort pid = 0;
                uint infoSize = 32;
                IntPtr infoBuf = Marshal.AllocHGlobal((int)infoSize);
                try
                {
                    Marshal.WriteInt32(infoBuf, 0, (int)infoSize);
                    if (GetRawInputDeviceInfo(header.hDevice, RIDI_DEVICEINFO, infoBuf, ref infoSize) != unchecked((uint)-1))
                    {
                        uint devType = (uint)Marshal.ReadInt32(infoBuf, 4);
                        if (devType == RIM_TYPEHID)
                        {
                            vid = (ushort)Marshal.ReadInt32(infoBuf, 8);
                            pid = (ushort)Marshal.ReadInt32(infoBuf, 12);
                        }
                    }
                }
                finally
                {
                    Marshal.FreeHGlobal(infoBuf);
                }

                packet = new RawInputPacket
                {
                    DeviceType = RIM_TYPEHID,
                    DeviceHandle = header.hDevice,
                    DeviceId = deviceId,
                    HidVendorId = vid,
                    HidProductId = pid,
                    HidReport = report
                };
                return true;
            }

            return false;
        }
        finally
        {
            Marshal.FreeHGlobal(buffer);
        }
    }

    private static int NormalizeRawVirtualKey(ushort vkey, ushort makeCode, ushort flags)
    {
        bool isE0 = (flags & RI_KEY_E0) != 0;
        return vkey switch
        {
            0x10 => (makeCode == 0x36 || isE0) ? VK_RSHIFT : VK_LSHIFT,
            0x11 => isE0 ? VK_RCONTROL : VK_LCONTROL,
            0x12 => isE0 ? VK_RMENU : VK_LMENU,
            _ => vkey
        };
    }

    public static bool RegisterGamepadRawInput(IntPtr hwnd)
    {
        var devices = new[]
        {
            new RAWINPUTDEVICE
            {
                usUsagePage = HID_USAGE_PAGE_GENERIC,
                usUsage = HID_USAGE_GENERIC_GAMEPAD,
                dwFlags = RIDEV_INPUTSINK,
                hwndTarget = hwnd
            },
            new RAWINPUTDEVICE
            {
                usUsagePage = HID_USAGE_PAGE_GENERIC,
                usUsage = HID_USAGE_GENERIC_JOYSTICK,
                dwFlags = RIDEV_INPUTSINK,
                hwndTarget = hwnd
            }
        };
        return RegisterRawInputDevices(devices, (uint)devices.Length, (uint)Marshal.SizeOf<RAWINPUTDEVICE>());
    }

    public static bool TryReadRawHidReport(IntPtr lParam, out ushort vendorId, out ushort productId, out byte[] report)
    {
        vendorId = 0;
        productId = 0;
        report = [];

        uint size = 0;
        uint headerSize = (uint)Marshal.SizeOf<RAWINPUTHEADER>();
        if (GetRawInputData(lParam, RID_INPUT, IntPtr.Zero, ref size, headerSize) != 0 || size < headerSize + 8)
            return false;

        IntPtr buffer = Marshal.AllocHGlobal((int)size);
        try
        {
            if (GetRawInputData(lParam, RID_INPUT, buffer, ref size, headerSize) != size)
                return false;

            var header = Marshal.PtrToStructure<RAWINPUTHEADER>(buffer);
            if (header.dwType != RIM_TYPEHID)
                return false;

            uint dwSizeHid = (uint)Marshal.ReadInt32(buffer, (int)headerSize);
            uint dwCount = (uint)Marshal.ReadInt32(buffer, (int)headerSize + 4);
            if (dwSizeHid == 0 || dwCount == 0 || size < headerSize + 8 + dwSizeHid)
                return false;

            report = new byte[dwSizeHid];
            Marshal.Copy(IntPtr.Add(buffer, (int)headerSize + 8), report, 0, (int)dwSizeHid);

            uint infoSize = 32;
            IntPtr infoBuf = Marshal.AllocHGlobal((int)infoSize);
            try
            {
                Marshal.WriteInt32(infoBuf, 0, (int)infoSize);
                if (GetRawInputDeviceInfo(header.hDevice, RIDI_DEVICEINFO, infoBuf, ref infoSize) != unchecked((uint)-1))
                {
                    uint devType = (uint)Marshal.ReadInt32(infoBuf, 4);
                    if (devType == RIM_TYPEHID)
                    {
                        vendorId = (ushort)Marshal.ReadInt32(infoBuf, 8);
                        productId = (ushort)Marshal.ReadInt32(infoBuf, 12);
                    }
                }
            }
            finally
            {
                Marshal.FreeHGlobal(infoBuf);
            }

            return true;
        }
        finally
        {
            Marshal.FreeHGlobal(buffer);
        }
    }

    public static bool TryReadRawMouseDelta(IntPtr lParam, out int dx, out int dy)
    {
        dx = 0;
        dy = 0;

        uint size = 0;
        uint headerSize = (uint)Marshal.SizeOf<RAWINPUTHEADER>();
        if (GetRawInputData(lParam, RID_INPUT, IntPtr.Zero, ref size, headerSize) != 0 || size == 0)
            return false;

        IntPtr buffer = Marshal.AllocHGlobal((int)size);
        try
        {
            if (GetRawInputData(lParam, RID_INPUT, buffer, ref size, headerSize) != size)
                return false;

            var header = Marshal.PtrToStructure<RAWINPUTHEADER>(buffer);
            if (header.dwType != RIM_TYPEMOUSE || size < headerSize + Marshal.SizeOf<RAWMOUSE>())
                return false;

            var mouse = Marshal.PtrToStructure<RAWMOUSE>(IntPtr.Add(buffer, (int)headerSize));
            if ((mouse.usFlags & MOUSE_MOVE_ABSOLUTE) != 0)
                return false;

            dx = mouse.lLastX;
            dy = mouse.lLastY;
            return dx != 0 || dy != 0;
        }
        finally
        {
            Marshal.FreeHGlobal(buffer);
        }
    }

    /// <summary>
    /// Returns false when Windows switches away from the normal "Default" interactive desktop
    /// (for example, Ctrl+Alt+Del Winlogon screen, lock screen, or UAC secure prompt).
    /// </summary>
    public static bool IsOnDefaultInputDesktop()
    {
        IntPtr hDesktop = OpenInputDesktop(0, false, DESKTOP_READOBJECTS);
        if (hDesktop == IntPtr.Zero)
            return false;

        try
        {
            const uint bufferBytes = 256;
            IntPtr namePtr = Marshal.AllocHGlobal((int)bufferBytes);
            try
            {
                if (!GetUserObjectInformation(hDesktop, UOI_NAME, namePtr, bufferBytes, out uint needed))
                    return false;

                string? name = Marshal.PtrToStringUni(namePtr);
                return string.Equals(name, "Default", StringComparison.OrdinalIgnoreCase);
            }
            finally
            {
                Marshal.FreeHGlobal(namePtr);
            }
        }
        finally
        {
            CloseDesktop(hDesktop);
        }
    }
}
