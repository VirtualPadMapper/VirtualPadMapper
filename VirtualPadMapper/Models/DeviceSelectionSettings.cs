namespace VirtualPadMapper.Models;

/// <summary>
/// Per-profile hardware device filters for multi-keyboard, multi-mouse, and multi-controller setups.
/// Null / -1 means accept input from any connected device.
/// </summary>
public sealed class DeviceSelectionSettings
{
    public string? SelectedKeyboardId { get; set; }
    public string? SelectedMouseId { get; set; }
    public int SelectedXInputSlot { get; set; } = -1; // -1 = Auto (first connected)
    public string? SelectedHidGamepadId { get; set; }

    public static bool MatchesDevice(string? selectedId, string? actualId)
    {
        if (string.IsNullOrWhiteSpace(selectedId))
            return true;

        return !string.IsNullOrWhiteSpace(actualId) &&
               string.Equals(selectedId, actualId, StringComparison.OrdinalIgnoreCase);
    }
}
