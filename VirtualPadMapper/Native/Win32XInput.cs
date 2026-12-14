using System.Runtime.InteropServices;

namespace VirtualPadMapper.Native;

/// <summary>
/// Win32 XInput P/Invoke wrapper for reading physical Xbox/XInput controllers and setting vibration motors.
/// </summary>
internal static class Win32XInput
{
    public const uint ERROR_SUCCESS = 0;

    public const ushort XINPUT_GAMEPAD_DPAD_UP = 0x0001;
    public const ushort XINPUT_GAMEPAD_DPAD_DOWN = 0x0002;
    public const ushort XINPUT_GAMEPAD_DPAD_LEFT = 0x0004;
    public const ushort XINPUT_GAMEPAD_DPAD_RIGHT = 0x0008;
    public const ushort XINPUT_GAMEPAD_START = 0x0010;
    public const ushort XINPUT_GAMEPAD_BACK = 0x0020;
    public const ushort XINPUT_GAMEPAD_LEFT_THUMB = 0x0040;
    public const ushort XINPUT_GAMEPAD_RIGHT_THUMB = 0x0080;
    public const ushort XINPUT_GAMEPAD_LEFT_SHOULDER = 0x0100;
    public const ushort XINPUT_GAMEPAD_RIGHT_SHOULDER = 0x0200;
    public const ushort XINPUT_GAMEPAD_GUIDE = 0x0400;
    public const ushort XINPUT_GAMEPAD_A = 0x1000;
    public const ushort XINPUT_GAMEPAD_B = 0x2000;
    public const ushort XINPUT_GAMEPAD_X = 0x4000;
    public const ushort XINPUT_GAMEPAD_Y = 0x8000;

    [StructLayout(LayoutKind.Sequential)]
    public struct XINPUT_GAMEPAD
    {
        public ushort wButtons;
        public byte bLeftTrigger;
        public byte bRightTrigger;
        public short sThumbLX;
        public short sThumbLY;
        public short sThumbRX;
        public short sThumbRY;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct XINPUT_STATE
    {
        public uint dwPacketNumber;
        public XINPUT_GAMEPAD Gamepad;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct XINPUT_VIBRATION
    {
        public ushort wLeftMotorSpeed;
        public ushort wRightMotorSpeed;
    }

    [DllImport("xinput1_4.dll")]
    private static extern uint XInputGetState(uint dwUserIndex, out XINPUT_STATE pState);

    [DllImport("xinput1_4.dll", EntryPoint = "#100")]
    private static extern uint XInputGetStateEx(uint dwUserIndex, out XINPUT_STATE pState);

    [DllImport("xinput1_4.dll")]
    private static extern uint XInputSetState(uint dwUserIndex, ref XINPUT_VIBRATION pVibration);

    public static bool TryReadGamepad(int userIndex, out XINPUT_GAMEPAD gamepad)
    {
        try
        {
            uint result;
            XINPUT_STATE state;
            try
            {
                result = XInputGetStateEx((uint)userIndex, out state);
            }
            catch (EntryPointNotFoundException)
            {
                result = XInputGetState((uint)userIndex, out state);
            }

            if (result == ERROR_SUCCESS)
            {
                gamepad = state.Gamepad;
                return true;
            }
        }
        catch
        {
            // Ignore missing xinput1_4.dll on non-supported environments.
        }

        gamepad = default;
        return false;
    }

    public static void SetVibration(int userIndex, byte largeMotor, byte smallMotor)
    {
        try
        {
            var vibration = new XINPUT_VIBRATION
            {
                wLeftMotorSpeed = (ushort)(largeMotor * 257),
                wRightMotorSpeed = (ushort)(smallMotor * 257)
            };
            _ = XInputSetState((uint)userIndex, ref vibration);
        }
        catch
        {
            // Ignore vibration failures when controller disconnects.
        }
    }
}
