namespace VirtualPadMapper.Models;

/// <summary>
/// Configures how digital keyboard stick bindings (e.g. WASD) scale analog deflection.
/// </summary>
public sealed class StickKeyboardSettings
{
    public double LeftStickDeflection { get; set; } = 1.0;
    public int? WalkModifierVirtualKey { get; set; }
    public double WalkDeflection { get; set; } = 0.45;
    public int RampUpMs { get; set; } = 0;
}
