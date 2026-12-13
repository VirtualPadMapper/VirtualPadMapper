using Nefarius.ViGEm.Client;
using Nefarius.ViGEm.Client.Exceptions;
using Nefarius.ViGEm.Client.Targets;
using Nefarius.ViGEm.Client.Targets.DualShock4;
using Nefarius.ViGEm.Client.Targets.Xbox360;
using VirtualPadMapper.Models;

namespace VirtualPadMapper.Services;

public sealed record DriverStatus(bool IsInstalled, string Message);

/// <summary>
/// Manages the ViGEmBus virtual Xbox 360 or DualShock 4 controller lifecycle and state submission.
/// </summary>
public sealed class VirtualControllerService : IDisposable
{
    private readonly object _sync = new();
    private ViGEmClient? _client;
    private IXbox360Controller? _xbox;
    private IDualShock4Controller? _ds4;
    private ControllerType _activeType;

    public event Action<byte, byte>? RumbleReceived;

    public bool IsConnected
    {
        get
        {
            lock (_sync)
                return _xbox is not null || _ds4 is not null;
        }
    }

    public static DriverStatus CheckDriverStatus()
    {
        try
        {
            using var client = new ViGEmClient();
            return new DriverStatus(true, "ViGEmBus driver detected and ready.");
        }
        catch (VigemBusNotFoundException)
        {
            return new DriverStatus(false, "ViGEmBus driver is not installed. Click 'Install ViGEmBus' to download it.");
        }
        catch (VigemBusVersionMismatchException ex)
        {
            return new DriverStatus(false, $"ViGEmBus version mismatch: {ex.Message}");
        }
        catch (Exception ex)
        {
            return new DriverStatus(false, $"ViGEmBus unavailable: {ex.Message}");
        }
    }

    public void Connect(ControllerType controllerType)
    {
        lock (_sync)
        {
            DisconnectInternal();

            _client = new ViGEmClient();
            _activeType = controllerType;

            if (controllerType == ControllerType.Xbox360)
            {
                var controller = _client.CreateXbox360Controller();
                controller.AutoSubmitReport = false;
                controller.FeedbackReceived += (_, args) => RumbleReceived?.Invoke(args.LargeMotor, args.SmallMotor);
                controller.Connect();
                _xbox = controller;
            }
            else
            {
                var controller = _client.CreateDualShock4Controller();
                controller.AutoSubmitReport = false;
                controller.FeedbackReceived += (_, args) => RumbleReceived?.Invoke(args.LargeMotor, args.SmallMotor);
                controller.Connect();
                _ds4 = controller;
            }
        }
    }

    public void Disconnect()
    {
        lock (_sync)
            DisconnectInternal();
    }

    public void UpdateState(VirtualGamepadState state)
    {
        lock (_sync)
        {
            if (_xbox is not null && _activeType == ControllerType.Xbox360)
            {
                ApplyXboxState(_xbox, state);
                _xbox.SubmitReport();
            }
            else if (_ds4 is not null && _activeType == ControllerType.DualShock4)
            {
                ApplyDualShock4State(_ds4, state);
                _ds4.SubmitReport();
            }
        }
    }

    private void DisconnectInternal()
    {
        try
        {
            if (_xbox is not null)
            {
                ApplyXboxState(_xbox, new VirtualGamepadState());
                _xbox.SubmitReport();
                _xbox.Disconnect();
            }
        }
        catch
        {
            // Ignore disconnect errors during cleanup.
        }
        finally
        {
            _xbox = null;
        }

        try
        {
            if (_ds4 is not null)
            {
                ApplyDualShock4State(_ds4, new VirtualGamepadState());
                _ds4.SubmitReport();
                _ds4.Disconnect();
            }
        }
        catch
        {
            // Ignore disconnect errors during cleanup.
        }
        finally
        {
            _ds4 = null;
        }

        try
        {
            _client?.Dispose();
        }
        catch
        {
            // Ignore client dispose errors.
        }
        finally
        {
            _client = null;
        }
    }

    private static void ApplyXboxState(IXbox360Controller xbox, VirtualGamepadState state)
    {
        xbox.SetButtonState(Xbox360Button.A, state.IsPressed(GamepadTarget.A));
        xbox.SetButtonState(Xbox360Button.B, state.IsPressed(GamepadTarget.B));
        xbox.SetButtonState(Xbox360Button.X, state.IsPressed(GamepadTarget.X));
        xbox.SetButtonState(Xbox360Button.Y, state.IsPressed(GamepadTarget.Y));
        xbox.SetButtonState(Xbox360Button.LeftShoulder, state.IsPressed(GamepadTarget.LeftBumper));
        xbox.SetButtonState(Xbox360Button.RightShoulder, state.IsPressed(GamepadTarget.RightBumper));
        xbox.SetButtonState(Xbox360Button.LeftThumb, state.IsPressed(GamepadTarget.LeftStickClick));
        xbox.SetButtonState(Xbox360Button.RightThumb, state.IsPressed(GamepadTarget.RightStickClick));
        xbox.SetButtonState(Xbox360Button.Start, state.IsPressed(GamepadTarget.Start));
        xbox.SetButtonState(Xbox360Button.Back, state.IsPressed(GamepadTarget.Back));
        xbox.SetButtonState(Xbox360Button.Guide, state.IsPressed(GamepadTarget.Guide));

        xbox.SetButtonState(Xbox360Button.Up, state.IsPressed(GamepadTarget.DPadUp));
        xbox.SetButtonState(Xbox360Button.Down, state.IsPressed(GamepadTarget.DPadDown));
        xbox.SetButtonState(Xbox360Button.Left, state.IsPressed(GamepadTarget.DPadLeft));
        xbox.SetButtonState(Xbox360Button.Right, state.IsPressed(GamepadTarget.DPadRight));

        xbox.SetSliderValue(Xbox360Slider.LeftTrigger, state.LeftTrigger);
        xbox.SetSliderValue(Xbox360Slider.RightTrigger, state.RightTrigger);

        xbox.SetAxisValue(Xbox360Axis.LeftThumbX, ToXboxAxis(state.LeftStickX));
        xbox.SetAxisValue(Xbox360Axis.LeftThumbY, ToXboxAxis(state.LeftStickY));
        xbox.SetAxisValue(Xbox360Axis.RightThumbX, ToXboxAxis(state.RightStickX));
        xbox.SetAxisValue(Xbox360Axis.RightThumbY, ToXboxAxis(state.RightStickY));
    }

    private static void ApplyDualShock4State(IDualShock4Controller ds4, VirtualGamepadState state)
    {
        ds4.SetButtonState(DualShock4Button.Cross, state.IsPressed(GamepadTarget.A));
        ds4.SetButtonState(DualShock4Button.Circle, state.IsPressed(GamepadTarget.B));
        ds4.SetButtonState(DualShock4Button.Square, state.IsPressed(GamepadTarget.X));
        ds4.SetButtonState(DualShock4Button.Triangle, state.IsPressed(GamepadTarget.Y));
        ds4.SetButtonState(DualShock4Button.ShoulderLeft, state.IsPressed(GamepadTarget.LeftBumper));
        ds4.SetButtonState(DualShock4Button.ShoulderRight, state.IsPressed(GamepadTarget.RightBumper));
        ds4.SetButtonState(DualShock4Button.ThumbLeft, state.IsPressed(GamepadTarget.LeftStickClick));
        ds4.SetButtonState(DualShock4Button.ThumbRight, state.IsPressed(GamepadTarget.RightStickClick));
        ds4.SetButtonState(DualShock4Button.Options, state.IsPressed(GamepadTarget.Start));
        ds4.SetButtonState(DualShock4Button.Share, state.IsPressed(GamepadTarget.Back));

        ds4.SetButtonState(DualShock4Button.TriggerLeft, state.LeftTrigger > 0);
        ds4.SetButtonState(DualShock4Button.TriggerRight, state.RightTrigger > 0);
        ds4.SetSliderValue(DualShock4Slider.LeftTrigger, state.LeftTrigger);
        ds4.SetSliderValue(DualShock4Slider.RightTrigger, state.RightTrigger);

        byte special = 0;
        if (state.IsPressed(GamepadTarget.Guide))
            special |= (byte)DualShock4SpecialButton.Ps.Value;
        if (state.IsPressed(GamepadTarget.TouchpadClick))
            special |= (byte)DualShock4SpecialButton.Touchpad.Value;
        ds4.SetSpecialButtonsFull(special);

        ds4.SetDPadDirection(ResolveDs4DPad(
            state.IsPressed(GamepadTarget.DPadUp),
            state.IsPressed(GamepadTarget.DPadDown),
            state.IsPressed(GamepadTarget.DPadLeft),
            state.IsPressed(GamepadTarget.DPadRight)));

        // DualShock 4 Y axis uses 0 = Up, 128 = Center, 255 = Down.
        ds4.SetAxisValue(DualShock4Axis.LeftThumbX, ToDs4Axis(state.LeftStickX));
        ds4.SetAxisValue(DualShock4Axis.LeftThumbY, ToDs4Axis(-state.LeftStickY));
        ds4.SetAxisValue(DualShock4Axis.RightThumbX, ToDs4Axis(state.RightStickX));
        ds4.SetAxisValue(DualShock4Axis.RightThumbY, ToDs4Axis(-state.RightStickY));
    }

    private static DualShock4DPadDirection ResolveDs4DPad(bool up, bool down, bool left, bool right)
    {
        if (up && down) { up = false; down = false; }
        if (left && right) { left = false; right = false; }

        if (up && right) return DualShock4DPadDirection.Northeast;
        if (up && left) return DualShock4DPadDirection.Northwest;
        if (down && right) return DualShock4DPadDirection.Southeast;
        if (down && left) return DualShock4DPadDirection.Southwest;
        if (up) return DualShock4DPadDirection.North;
        if (down) return DualShock4DPadDirection.South;
        if (left) return DualShock4DPadDirection.West;
        if (right) return DualShock4DPadDirection.East;
        return DualShock4DPadDirection.None;
    }

    private static short ToXboxAxis(double normalized)
    {
        double clamped = Math.Clamp(normalized, -1.0, 1.0);
        int scaled = (int)Math.Round(clamped * 32767.0);
        return (short)Math.Clamp(scaled, short.MinValue, short.MaxValue);
    }

    private static byte ToDs4Axis(double normalized)
    {
        double clamped = Math.Clamp(normalized, -1.0, 1.0);
        int scaled = (int)Math.Round((clamped * 0.5 + 0.5) * 255.0);
        return (byte)Math.Clamp(scaled, byte.MinValue, byte.MaxValue);
    }

    public void Dispose()
    {
        Disconnect();
    }
}
