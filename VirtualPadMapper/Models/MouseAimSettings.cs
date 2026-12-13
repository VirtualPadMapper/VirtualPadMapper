namespace VirtualPadMapper.Models;

public enum DeadzoneShape
{
    Circular,
    Axial
}

public enum StickTarget
{
    RightStick,
    LeftStick
}

/// <summary>
/// Configures mouse-to-analog-stick conversion, including anti-deadzone compensation for aiming.
/// </summary>
public sealed class MouseAimSettings
{
    public bool Enabled { get; set; } = true;
    public StickTarget TargetStick { get; set; } = StickTarget.RightStick;
    public double SensitivityX { get; set; } = 1.2;
    public double SensitivityY { get; set; } = 1.2;

    /// <summary>
    /// Minimum stick deflection [0.0, 0.7] applied as soon as the mouse moves,
    /// allowing aim movements to bypass the game's internal deadzone.
    /// </summary>
    public double AntiDeadzone { get; set; } = 0.18;

    public DeadzoneShape DeadzoneShape { get; set; } = DeadzoneShape.Circular;

    /// <summary>
    /// Power exponent applied to normalized stick deflection (1.0 = linear, &gt; 1.0 = finer micro-aim).
    /// </summary>
    public double ResponseCurve { get; set; } = 1.0;

    /// <summary>
    /// Exponential velocity smoothing / decay factor [0.0, 0.9].
    /// </summary>
    public double Smoothing { get; set; } = 0.25;

    /// <summary>
    /// Velocity magnitude below which output snaps cleanly to zero to eliminate drift.
    /// </summary>
    public double MinInputThreshold { get; set; } = 0.4;

    /// <summary>
    /// Mouse delta (after sensitivity) corresponding to 100% full stick deflection.
    /// </summary>
    public double MaxDeltaForFullDeflection { get; set; } = 45.0;

    public bool InvertY { get; set; } = false;

    public bool AdsSensitivityEnabled { get; set; } = true;
    public double AdsSensitivityMultiplier { get; set; } = 0.60;
}
