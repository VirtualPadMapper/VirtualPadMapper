namespace VirtualPadMapper.Models;

public enum InputDeviceKind
{
    Keyboard,
    Mouse,
    HidGamepad
}

public sealed record InputDeviceInfo(
    string? DeviceId,
    string DisplayName,
    InputDeviceKind Kind,
    IntPtr Handle)
{
    public override string ToString() => DisplayName;
}

public sealed record XInputSlotOption(int SlotIndex, string Label)
{
    public override string ToString() => Label;
}
