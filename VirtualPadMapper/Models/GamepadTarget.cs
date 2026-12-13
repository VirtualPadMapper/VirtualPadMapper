namespace VirtualPadMapper.Models;

/// <summary>
/// Logical gamepad outputs that physical keyboard/mouse inputs can be mapped to.
/// </summary>
public enum GamepadTarget
{
    A,
    B,
    X,
    Y,
    LeftBumper,
    RightBumper,
    LeftTrigger,
    RightTrigger,
    LeftStickClick,
    RightStickClick,
    Start,
    Back,
    Guide,
    TouchpadClick,
    DPadUp,
    DPadDown,
    DPadLeft,
    DPadRight,
    LeftStickUp,
    LeftStickDown,
    LeftStickLeft,
    LeftStickRight,
    RightStickUp,
    RightStickDown,
    RightStickLeft,
    RightStickRight
}

/// <summary>
/// Provides display labels for gamepad targets tailored to Xbox or PlayStation layouts.
/// </summary>
public static class GamepadTargetLabels
{
    public static string GetLabel(GamepadTarget target, ControllerType controllerType)
    {
        if (controllerType == ControllerType.DualShock4)
        {
            return target switch
            {
                GamepadTarget.A => "Cross (✕)",
                GamepadTarget.B => "Circle (○)",
                GamepadTarget.X => "Square (□)",
                GamepadTarget.Y => "Triangle (△)",
                GamepadTarget.LeftBumper => "L1",
                GamepadTarget.RightBumper => "R1",
                GamepadTarget.LeftTrigger => "L2",
                GamepadTarget.RightTrigger => "R2",
                GamepadTarget.LeftStickClick => "L3",
                GamepadTarget.RightStickClick => "R3",
                GamepadTarget.Start => "Options",
                GamepadTarget.Back => "Share",
                GamepadTarget.Guide => "PS",
                GamepadTarget.TouchpadClick => "Touchpad Click",
                _ => GetCommonLabel(target)
            };
        }

        return target switch
        {
            GamepadTarget.A => "A",
            GamepadTarget.B => "B",
            GamepadTarget.X => "X",
            GamepadTarget.Y => "Y",
            GamepadTarget.LeftBumper => "LB",
            GamepadTarget.RightBumper => "RB",
            GamepadTarget.LeftTrigger => "LT",
            GamepadTarget.RightTrigger => "RT",
            GamepadTarget.LeftStickClick => "LS Click",
            GamepadTarget.RightStickClick => "RS Click",
            GamepadTarget.Start => "Start / Menu",
            GamepadTarget.Back => "Back / View",
            GamepadTarget.Guide => "Xbox Guide",
            GamepadTarget.TouchpadClick => "Touchpad (DualShock)",
            _ => GetCommonLabel(target)
        };
    }

    private static string GetCommonLabel(GamepadTarget target) => target switch
    {
        GamepadTarget.DPadUp => "D-Pad Up",
        GamepadTarget.DPadDown => "D-Pad Down",
        GamepadTarget.DPadLeft => "D-Pad Left",
        GamepadTarget.DPadRight => "D-Pad Right",
        GamepadTarget.LeftStickUp => "Left Stick Up",
        GamepadTarget.LeftStickDown => "Left Stick Down",
        GamepadTarget.LeftStickLeft => "Left Stick Left",
        GamepadTarget.LeftStickRight => "Left Stick Right",
        GamepadTarget.RightStickUp => "Right Stick Up",
        GamepadTarget.RightStickDown => "Right Stick Down",
        GamepadTarget.RightStickLeft => "Right Stick Left",
        GamepadTarget.RightStickRight => "Right Stick Right",
        _ => target.ToString()
    };
}
