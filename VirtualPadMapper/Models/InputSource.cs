using System.Text.Json.Serialization;

namespace VirtualPadMapper.Models;

public enum InputKind
{
    Keyboard,
    MouseButton
}

public enum MouseButtonKind
{
    None,
    Left,
    Right,
    Middle,
    XButton1,
    XButton2,
    WheelUp,
    WheelDown
}

/// <summary>
/// Identifies a physical keyboard key or mouse button source.
/// </summary>
public sealed class InputSource : IEquatable<InputSource>
{
    public InputKind Kind { get; set; }
    public int VirtualKeyCode { get; set; }
    public MouseButtonKind MouseButton { get; set; }

    public InputSource() { }

    public static InputSource FromKey(int virtualKeyCode) => new()
    {
        Kind = InputKind.Keyboard,
        VirtualKeyCode = virtualKeyCode,
        MouseButton = MouseButtonKind.None
    };

    public static InputSource FromMouse(MouseButtonKind button) => new()
    {
        Kind = InputKind.MouseButton,
        VirtualKeyCode = 0,
        MouseButton = button
    };

    [JsonIgnore]
    public string DisplayName => Kind == InputKind.MouseButton
        ? GetMouseButtonName(MouseButton)
        : GetKeyName(VirtualKeyCode);

    public static string GetMouseButtonName(MouseButtonKind button) => button switch
    {
        MouseButtonKind.Left => "LMB (Left Click)",
        MouseButtonKind.Right => "RMB (Right Click)",
        MouseButtonKind.Middle => "MMB (Middle Click)",
        MouseButtonKind.XButton1 => "Mouse 4 (Back)",
        MouseButtonKind.XButton2 => "Mouse 5 (Forward)",
        MouseButtonKind.WheelUp => "Mouse Wheel Up",
        MouseButtonKind.WheelDown => "Mouse Wheel Down",
        _ => "Unknown Mouse"
    };

    public static string GetKeyName(int vk)
    {
        if (vk is >= 0x41 and <= 0x5A) // A-Z
            return ((char)vk).ToString();
        if (vk is >= 0x30 and <= 0x39) // 0-9
            return ((char)vk).ToString();
        if (vk is >= 0x70 and <= 0x87) // F1-F24
            return $"F{vk - 0x6F}";
        if (vk is >= 0x60 and <= 0x69) // Numpad 0-9
            return $"Num {vk - 0x60}";

        return vk switch
        {
            0x08 => "Backspace",
            0x09 => "Tab",
            0x0D => "Enter",
            0x10 => "Shift",
            0x11 => "Ctrl",
            0x12 => "Alt",
            0x13 => "Pause",
            0x14 => "CapsLock",
            0x1B => "Escape",
            0x20 => "Space",
            0x21 => "PageUp",
            0x22 => "PageDown",
            0x23 => "End",
            0x24 => "Home",
            0x25 => "Left Arrow",
            0x26 => "Up Arrow",
            0x27 => "Right Arrow",
            0x28 => "Down Arrow",
            0x2D => "Insert",
            0x2E => "Delete",
            0x2C => "PrintScreen",
            0x5B => "LWin",
            0x5C => "RWin",
            0x5D => "Apps / Menu",
            0x6A => "Num *",
            0x6B => "Num +",
            0x6D => "Num -",
            0x6E => "Num .",
            0x6F => "Num /",
            0x90 => "NumLock",
            0x91 => "ScrollLock",
            0xA0 => "LShift",
            0xA1 => "RShift",
            0xA2 => "LCtrl",
            0xA3 => "RCtrl",
            0xA4 => "LAlt",
            0xA5 => "RAlt",
            0xBA => ";",
            0xBB => "=",
            0xBC => ",",
            0xBD => "-",
            0xBE => ".",
            0xBF => "/",
            0xC0 => "`",
            0xDB => "[",
            0xDC => "\\",
            0xDD => "]",
            0xDE => "'",
            _ => $"VK 0x{vk:X2}"
        };
    }

    public bool Equals(InputSource? other)
    {
        if (other is null) return false;
        if (ReferenceEquals(this, other)) return true;
        return Kind == other.Kind &&
               (Kind == InputKind.Keyboard
                   ? VirtualKeyCode == other.VirtualKeyCode
                   : MouseButton == other.MouseButton);
    }

    public override bool Equals(object? obj) => Equals(obj as InputSource);

    public override int GetHashCode() => Kind == InputKind.Keyboard
        ? HashCode.Combine(Kind, VirtualKeyCode)
        : HashCode.Combine(Kind, MouseButton);

    public override string ToString() => DisplayName;
}
