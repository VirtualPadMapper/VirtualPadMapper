namespace VirtualPadMapper.Models;

public enum RemapDirection
{
    KeyboardMouseToVirtualPad,
    PhysicalPadToKeyboardMouse,
    PhysicalPadToVirtualPad
}

public enum ActivatorType
{
    Normal,
    SingleTap,
    DoubleTap,
    LongPress
}

public enum GyroActivationMode
{
    Always,
    HoldLeftTrigger,
    HoldCustomKey
}

public enum GyroOutputMode
{
    RightStick,
    MouseCursor
}
