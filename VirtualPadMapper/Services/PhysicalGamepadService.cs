using VirtualPadMapper.Models;
using VirtualPadMapper.Native;

namespace VirtualPadMapper.Services;

/// <summary>
/// Reads the first connected physical XInput gamepad and applies optional deadzone/curve shaping or rumble.
/// </summary>
public sealed class PhysicalGamepadService
{
    public int ConnectedUserIndex { get; private set; } = -1;

    public bool TryReadState(double stickDeadzone, double stickCurve, out VirtualGamepadState state, int preferredSlot = -1)
    {
        state = new VirtualGamepadState();

        int start = preferredSlot is >= 0 and <= 3 ? preferredSlot : 0;
        int end = preferredSlot is >= 0 and <= 3 ? preferredSlot : 3;

        for (int i = start; i <= end; i++)
        {
            if (!Win32XInput.TryReadGamepad(i, out var pad))
                continue;

            ConnectedUserIndex = i;

            ushort b = pad.wButtons;
            AddIfFlag(state, b, Win32XInput.XINPUT_GAMEPAD_A, GamepadTarget.A);
            AddIfFlag(state, b, Win32XInput.XINPUT_GAMEPAD_B, GamepadTarget.B);
            AddIfFlag(state, b, Win32XInput.XINPUT_GAMEPAD_X, GamepadTarget.X);
            AddIfFlag(state, b, Win32XInput.XINPUT_GAMEPAD_Y, GamepadTarget.Y);
            AddIfFlag(state, b, Win32XInput.XINPUT_GAMEPAD_LEFT_SHOULDER, GamepadTarget.LeftBumper);
            AddIfFlag(state, b, Win32XInput.XINPUT_GAMEPAD_RIGHT_SHOULDER, GamepadTarget.RightBumper);
            AddIfFlag(state, b, Win32XInput.XINPUT_GAMEPAD_LEFT_THUMB, GamepadTarget.LeftStickClick);
            AddIfFlag(state, b, Win32XInput.XINPUT_GAMEPAD_RIGHT_THUMB, GamepadTarget.RightStickClick);
            AddIfFlag(state, b, Win32XInput.XINPUT_GAMEPAD_START, GamepadTarget.Start);
            AddIfFlag(state, b, Win32XInput.XINPUT_GAMEPAD_BACK, GamepadTarget.Back);
            AddIfFlag(state, b, Win32XInput.XINPUT_GAMEPAD_GUIDE, GamepadTarget.Guide);
            AddIfFlag(state, b, Win32XInput.XINPUT_GAMEPAD_DPAD_UP, GamepadTarget.DPadUp);
            AddIfFlag(state, b, Win32XInput.XINPUT_GAMEPAD_DPAD_DOWN, GamepadTarget.DPadDown);
            AddIfFlag(state, b, Win32XInput.XINPUT_GAMEPAD_DPAD_LEFT, GamepadTarget.DPadLeft);
            AddIfFlag(state, b, Win32XInput.XINPUT_GAMEPAD_DPAD_RIGHT, GamepadTarget.DPadRight);

            state.LeftTrigger = pad.bLeftTrigger;
            state.RightTrigger = pad.bRightTrigger;
            if (pad.bLeftTrigger > 30) state.PressedTargets.Add(GamepadTarget.LeftTrigger);
            if (pad.bRightTrigger > 30) state.PressedTargets.Add(GamepadTarget.RightTrigger);

            (state.LeftStickX, state.LeftStickY) = ShapeStick(pad.sThumbLX, pad.sThumbLY, stickDeadzone, stickCurve);
            (state.RightStickX, state.RightStickY) = ShapeStick(pad.sThumbRX, pad.sThumbRY, stickDeadzone, stickCurve);
            return true;
        }

        ConnectedUserIndex = -1;
        return false;
    }

    public void SetRumble(byte largeMotor, byte smallMotor)
    {
        if (ConnectedUserIndex >= 0)
            Win32XInput.SetVibration(ConnectedUserIndex, largeMotor, smallMotor);
    }

    private static void AddIfFlag(VirtualGamepadState state, ushort buttons, ushort flag, GamepadTarget target)
    {
        if ((buttons & flag) != 0)
            state.PressedTargets.Add(target);
    }

    private static (double X, double Y) ShapeStick(short rawX, short rawY, double deadzone, double curve)
    {
        double nx = Math.Clamp(rawX / 32767.0, -1.0, 1.0);
        double ny = Math.Clamp(rawY / 32767.0, -1.0, 1.0);

        double mag = Math.Sqrt(nx * nx + ny * ny);
        double dz = Math.Clamp(deadzone, 0.0, 0.5);
        if (mag <= dz || mag < 1e-6)
            return (0.0, 0.0);

        double remapped = Math.Clamp((mag - dz) / (1.0 - dz), 0.0, 1.0);
        double curved = Math.Pow(remapped, Math.Clamp(curve, 0.3, 3.0));
        double scale = curved / mag;
        return (Math.Clamp(nx * scale, -1.0, 1.0), Math.Clamp(ny * scale, -1.0, 1.0));
    }
}
