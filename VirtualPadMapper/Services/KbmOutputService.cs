using VirtualPadMapper.Models;
using VirtualPadMapper.Native;

namespace VirtualPadMapper.Services;

/// <summary>
/// Emits synthetic Windows keyboard keys, mouse clicks, wheel events, and smooth mouse cursor movement
/// for Physical Controller -> Keyboard &amp; Mouse mode.
/// </summary>
public sealed class KbmOutputService
{
    private readonly HashSet<InputSource> _heldOutputs = [];
    private double _mouseRemainderX;
    private double _mouseRemainderY;

    public void ApplyState(
        VirtualGamepadState physicalPad,
        GamepadToKbmSettings settings,
        double gyroMouseX = 0.0,
        double gyroMouseY = 0.0)
    {
        var desired = new HashSet<InputSource>();

        foreach (var binding in settings.Bindings)
        {
            if (physicalPad.IsPressed(binding.PhysicalButton))
                desired.Add(binding.Output);
        }

        if (settings.LeftStickToWasd)
        {
            if (physicalPad.LeftStickY > 0.35) desired.Add(InputSource.FromKey(0x57));  // W
            if (physicalPad.LeftStickY < -0.35) desired.Add(InputSource.FromKey(0x53)); // S
            if (physicalPad.LeftStickX < -0.35) desired.Add(InputSource.FromKey(0x41)); // A
            if (physicalPad.LeftStickX > 0.35) desired.Add(InputSource.FromKey(0x44));  // D
        }

        // Release keys/buttons no longer held.
        foreach (var prev in _heldOutputs.ToArray())
        {
            if (!desired.Contains(prev))
            {
                SendDigital(prev, false);
                _heldOutputs.Remove(prev);
            }
        }

        // Press newly held keys/buttons (or pulse wheel on rising edge).
        foreach (var next in desired)
        {
            if (!_heldOutputs.Contains(next))
            {
                SendDigital(next, true);
                _heldOutputs.Add(next);
            }
        }

        // Analog stick -> Mouse movement
        double moveX = gyroMouseX * 28.0;
        double moveY = -gyroMouseY * 28.0;

        if (settings.StickToMouseEnabled)
        {
            double sx = settings.MouseStick == StickTarget.RightStick ? physicalPad.RightStickX : physicalPad.LeftStickX;
            double sy = settings.MouseStick == StickTarget.RightStick ? physicalPad.RightStickY : physicalPad.LeftStickY;

            moveX += sx * settings.MouseSpeed;
            moveY += -sy * settings.MouseSpeed; // +Y stick is up, screen dy is negative.
        }

        _mouseRemainderX += moveX;
        _mouseRemainderY += moveY;

        int intDx = (int)Math.Truncate(_mouseRemainderX);
        int intDy = (int)Math.Truncate(_mouseRemainderY);
        _mouseRemainderX -= intDx;
        _mouseRemainderY -= intDy;

        if (intDx != 0 || intDy != 0)
            Win32SendInput.SendMouseMove(intDx, intDy);
    }

    public void ReleaseAll()
    {
        foreach (var held in _heldOutputs.ToArray())
            SendDigital(held, false);

        _heldOutputs.Clear();
        _mouseRemainderX = 0;
        _mouseRemainderY = 0;
    }

    private static void SendDigital(InputSource source, bool down)
    {
        if (source.Kind == InputKind.Keyboard)
        {
            Win32SendInput.SendKey(source.VirtualKeyCode, down);
            return;
        }

        if (source.MouseButton == MouseButtonKind.WheelUp)
        {
            if (down) Win32SendInput.SendMouseWheel(true);
            return;
        }

        if (source.MouseButton == MouseButtonKind.WheelDown)
        {
            if (down) Win32SendInput.SendMouseWheel(false);
            return;
        }

        Win32SendInput.SendMouseButton(source.MouseButton, down);
    }
}
