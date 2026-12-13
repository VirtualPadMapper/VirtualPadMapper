namespace VirtualPadMapper.Models;

/// <summary>
/// Supported virtual gamepad hardware targets emulated via ViGEmBus.
/// </summary>
public enum ControllerType
{
    Xbox360,
    DualShock4
}

public static class ControllerTypeLabels
{
    public static string GetLabel(ControllerType type) =>
        type == ControllerType.DualShock4 ? "DualShock" : "Xbox";
}
