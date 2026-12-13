using System.Runtime.InteropServices;
using VirtualPadMapper.Models;

namespace VirtualPadMapper.Native;

/// <summary>
/// Win32 SendInput and cursor helpers for Physical Controller -> Keyboard &amp; Mouse mode.
/// </summary>
internal static class Win32SendInput
{
    private const uint INPUT_MOUSE = 0;
    private const uint INPUT_KEYBOARD = 1;

    private const uint KEYEVENTF_EXTENDEDKEY = 0x0001;
    private const uint KEYEVENTF_KEYUP = 0x0002;
    private const uint KEYEVENTF_SCANCODE = 0x0008;

    private const uint MOUSEEVENTF_MOVE = 0x0001;
    private const uint MOUSEEVENTF_LEFTDOWN = 0x0002;
    private const uint MOUSEEVENTF_LEFTUP = 0x0004;
    private const uint MOUSEEVENTF_RIGHTDOWN = 0x0008;
    private const uint MOUSEEVENTF_RIGHTUP = 0x0010;
    private const uint MOUSEEVENTF_MIDDLEDOWN = 0x0020;
    private const uint MOUSEEVENTF_MIDDLEUP = 0x0040;
    private const uint MOUSEEVENTF_XDOWN = 0x0080;
    private const uint MOUSEEVENTF_XUP = 0x0100;
    private const uint MOUSEEVENTF_WHEEL = 0x0800;

    [StructLayout(LayoutKind.Sequential)]
    private struct INPUT
    {
        public uint type;
        public INPUTUNION U;
    }

    [StructLayout(LayoutKind.Explicit)]
    private struct INPUTUNION
    {
        [FieldOffset(0)] public MOUSEINPUT mi;
        [FieldOffset(0)] public KEYBDINPUT ki;
        [FieldOffset(0)] public HARDWAREINPUT hi;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MOUSEINPUT
    {
        public int dx;
        public int dy;
        public uint mouseData;
        public uint dwFlags;
        public uint time;
        public UIntPtr dwExtraInfo;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct KEYBDINPUT
    {
        public ushort wVk;
        public ushort wScan;
        public uint dwFlags;
        public uint time;
        public UIntPtr dwExtraInfo;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct HARDWAREINPUT
    {
        public uint uMsg;
        public ushort wParamL;
        public ushort wParamH;
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern uint SendInput(uint nInputs, [In] INPUT[] pInputs, int cbSize);

    [DllImport("user32.dll")]
    private static extern uint MapVirtualKey(uint uCode, uint uMapType);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetCursorPos(out Win32Input.POINT lpPoint);

    public static (int X, int Y) GetCursorPosition()
    {
        return GetCursorPos(out var pt) ? (pt.x, pt.y) : (0, 0);
    }

    public static void SendKey(int vk, bool down)
    {
        uint scan = MapVirtualKey((uint)vk, 0);
        uint flags = KEYEVENTF_SCANCODE;
        if (!down)
            flags |= KEYEVENTF_KEYUP;
        if (IsExtendedKey(vk))
            flags |= KEYEVENTF_EXTENDEDKEY;

        var inputs = new[]
        {
            new INPUT
            {
                type = INPUT_KEYBOARD,
                U = new INPUTUNION
                {
                    ki = new KEYBDINPUT
                    {
                        wVk = (ushort)vk,
                        wScan = (ushort)scan,
                        dwFlags = flags
                    }
                }
            }
        };

        _ = SendInput(1, inputs, Marshal.SizeOf<INPUT>());
    }

    public static void SendMouseButton(MouseButtonKind button, bool down)
    {
        uint flags = button switch
        {
            MouseButtonKind.Left => down ? MOUSEEVENTF_LEFTDOWN : MOUSEEVENTF_LEFTUP,
            MouseButtonKind.Right => down ? MOUSEEVENTF_RIGHTDOWN : MOUSEEVENTF_RIGHTUP,
            MouseButtonKind.Middle => down ? MOUSEEVENTF_MIDDLEDOWN : MOUSEEVENTF_MIDDLEUP,
            MouseButtonKind.XButton1 => down ? MOUSEEVENTF_XDOWN : MOUSEEVENTF_XUP,
            MouseButtonKind.XButton2 => down ? MOUSEEVENTF_XDOWN : MOUSEEVENTF_XUP,
            _ => 0
        };

        if (flags == 0)
            return;

        uint mouseData = button switch
        {
            MouseButtonKind.XButton1 => 1,
            MouseButtonKind.XButton2 => 2,
            _ => 0
        };

        var inputs = new[]
        {
            new INPUT
            {
                type = INPUT_MOUSE,
                U = new INPUTUNION
                {
                    mi = new MOUSEINPUT
                    {
                        dwFlags = flags,
                        mouseData = mouseData
                    }
                }
            }
        };

        _ = SendInput(1, inputs, Marshal.SizeOf<INPUT>());
    }

    public static void SendMouseWheel(bool up)
    {
        var inputs = new[]
        {
            new INPUT
            {
                type = INPUT_MOUSE,
                U = new INPUTUNION
                {
                    mi = new MOUSEINPUT
                    {
                        dwFlags = MOUSEEVENTF_WHEEL,
                        mouseData = unchecked((uint)(up ? 120 : -120))
                    }
                }
            }
        };

        _ = SendInput(1, inputs, Marshal.SizeOf<INPUT>());
    }

    public static void SendMouseMove(int dx, int dy)
    {
        if (dx == 0 && dy == 0)
            return;

        var inputs = new[]
        {
            new INPUT
            {
                type = INPUT_MOUSE,
                U = new INPUTUNION
                {
                    mi = new MOUSEINPUT
                    {
                        dx = dx,
                        dy = dy,
                        dwFlags = MOUSEEVENTF_MOVE
                    }
                }
            }
        };

        _ = SendInput(1, inputs, Marshal.SizeOf<INPUT>());
    }

    private static bool IsExtendedKey(int vk) => vk is
        0x21 or 0x22 or 0x23 or 0x24 or 0x25 or 0x26 or 0x27 or 0x28 or
        0x2D or 0x2E or 0xA3 or 0xA5 or 0x5B or 0x5C;
}
