using System.Text.RegularExpressions;
using VirtualPadMapper.Models;
using VirtualPadMapper.Native;

namespace VirtualPadMapper.Services;

/// <summary>
/// Enumerates connected keyboards, mice, XInput slots, and HID gamepads with friendly names.
/// </summary>
public static partial class DeviceDiscoveryService
{
    public static List<InputDeviceInfo> GetKeyboards() => GetDevicesByType(InputDeviceKind.Keyboard, "All Keyboards (Default)");

    public static List<InputDeviceInfo> GetMice() => GetDevicesByType(InputDeviceKind.Mouse, "All Mice (Default)");

    public static List<InputDeviceInfo> GetHidGamepads() => GetDevicesByType(InputDeviceKind.HidGamepad, "All HID Controllers (Default)");

    public static List<XInputSlotOption> GetXInputSlots()
    {
        var slots = new List<XInputSlotOption>
        {
            new(-1, "Auto (First Connected)")
        };

        for (int i = 0; i < 4; i++)
        {
            bool connected = Win32XInput.TryReadGamepad(i, out _);
            slots.Add(new XInputSlotOption(i, connected ? $"Controller #{i + 1} (Connected)" : $"Controller #{i + 1}"));
        }

        return slots;
    }

    private static List<InputDeviceInfo> GetDevicesByType(InputDeviceKind kind, string allLabel)
    {
        var result = new List<InputDeviceInfo>
        {
            new(null, allLabel, kind, IntPtr.Zero)
        };

        var rawDevices = Win32Input.EnumerateRawInputDevices();
        int index = 1;
        foreach (var dev in rawDevices)
        {
            bool matches = kind switch
            {
                InputDeviceKind.Keyboard => dev.DeviceType == Win32Input.RIM_TYPEKEYBOARD,
                InputDeviceKind.Mouse => dev.DeviceType == Win32Input.RIM_TYPEMOUSE,
                InputDeviceKind.HidGamepad => dev.DeviceType == Win32Input.RIM_TYPEHID &&
                                              dev.UsagePage == Win32Input.HID_USAGE_PAGE_GENERIC &&
                                              dev.Usage is Win32Input.HID_USAGE_GENERIC_GAMEPAD or Win32Input.HID_USAGE_GENERIC_JOYSTICK,
                _ => false
            };

            if (!matches)
                continue;

            string label = BuildFriendlyName(dev.DeviceId, kind, index++);
            result.Add(new InputDeviceInfo(dev.DeviceId, label, kind, dev.Handle));
        }

        return result;
    }

    public static string BuildFriendlyName(string rawPath, InputDeviceKind kind, int index)
    {
        string prefix = kind switch
        {
            InputDeviceKind.Keyboard => $"Keyboard #{index}",
            InputDeviceKind.Mouse => $"Mouse #{index}",
            _ => $"HID Controller #{index}"
        };

        if (string.IsNullOrWhiteSpace(rawPath))
            return prefix;

        var vidMatch = VidRegex().Match(rawPath);
        var pidMatch = PidRegex().Match(rawPath);
        if (vidMatch.Success && pidMatch.Success)
        {
            string vid = vidMatch.Groups[1].Value.ToUpperInvariant();
            string pid = pidMatch.Groups[1].Value.ToUpperInvariant();
            string vendor = GetVendorLabel(vid);
            return vendor.Length > 0
                ? $"{prefix} ({vendor} • {vid}:{pid})"
                : $"{prefix} (VID_{vid} • PID_{pid})";
        }

        if (rawPath.Contains("ACPI#", StringComparison.OrdinalIgnoreCase))
            return $"{prefix} (Built-in / PS2)";

        if (rawPath.Contains("BTHENUM", StringComparison.OrdinalIgnoreCase) ||
            rawPath.Contains("Bluetooth", StringComparison.OrdinalIgnoreCase))
            return $"{prefix} (Bluetooth)";

        return $"{prefix} (USB/HID)";
    }

    private static string GetVendorLabel(string vidHex) => vidHex switch
    {
        "054C" => "Sony",
        "045E" => "Microsoft",
        "046D" => "Logitech",
        "1532" => "Razer",
        "1038" => "SteelSeries",
        "1B1C" => "Corsair",
        "046A" => "Cherry",
        "0B05" => "ASUS",
        "28DE" => "Valve",
        "057E" => "Nintendo",
        "0F0D" => "HORI",
        _ => string.Empty
    };

    [GeneratedRegex(@"VID_([0-9A-Fa-f]{4})", RegexOptions.Compiled)]
    private static partial Regex VidRegex();

    [GeneratedRegex(@"PID_([0-9A-Fa-f]{4})", RegexOptions.Compiled)]
    private static partial Regex PidRegex();
}
