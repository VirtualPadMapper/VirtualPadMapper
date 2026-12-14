using System.Text.Json.Serialization;

namespace VirtualPadMapper.Models;

/// <summary>
/// Emergency stop / toggle hotkey and Ctrl+Alt+Del secure-desktop failsafe settings.
/// </summary>
public sealed class HotkeyConfig
{
    public bool RequireCtrl { get; set; } = true;
    public bool RequireAlt { get; set; } = true;
    public bool RequireShift { get; set; } = false;
    public int VirtualKeyCode { get; set; } = 0x23; // VK_END -> Ctrl+Alt+End
    public bool AutoDisableOnDesktopSwitch { get; set; } = true;
    public bool AllowAltTab { get; set; } = true;

    [JsonIgnore]
    public string DisplayName
    {
        get
        {
            var parts = new List<string>(4);
            if (RequireCtrl) parts.Add("Ctrl");
            if (RequireAlt) parts.Add("Alt");
            if (RequireShift) parts.Add("Shift");
            parts.Add(InputSource.GetKeyName(VirtualKeyCode));
            return string.Join(" + ", parts);
        }
    }
}

/// <summary>
/// Global hotkey to start remapping while idle.
/// </summary>
public sealed class StartHotkeyConfig
{
    public bool Enabled { get; set; } = true;
    public bool RequireCtrl { get; set; } = true;
    public bool RequireAlt { get; set; } = true;
    public bool RequireShift { get; set; } = false;
    public int VirtualKeyCode { get; set; } = 0x24; // VK_HOME -> Ctrl+Alt+Home

    [JsonIgnore]
    public string DisplayName
    {
        get
        {
            if (!Enabled)
                return "Disabled";

            var parts = new List<string>(4);
            if (RequireCtrl) parts.Add("Ctrl");
            if (RequireAlt) parts.Add("Alt");
            if (RequireShift) parts.Add("Shift");
            parts.Add(InputSource.GetKeyName(VirtualKeyCode));
            return string.Join(" + ", parts);
        }
    }
}
