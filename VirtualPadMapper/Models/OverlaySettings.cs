namespace VirtualPadMapper.Models;

/// <summary>
/// Controls the click-through on-screen HUD status pill and minimize-to-tray behavior.
/// </summary>
public sealed class OverlaySettings
{
    public bool ShowHudOverlay { get; set; } = true;
    public bool MinimizeToTray { get; set; } = true;
    public bool AdvancedUiMode { get; set; } = false;
}
