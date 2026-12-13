namespace VirtualPadMapper.Models;

/// <summary>
/// Configures DualSense / DualShock gyroscope aiming via HID Raw Input.
/// </summary>
public sealed class GyroSettings
{
    public bool Enabled { get; set; } = false;
    public GyroActivationMode Activation { get; set; } = GyroActivationMode.HoldLeftTrigger;
    public GyroOutputMode Output { get; set; } = GyroOutputMode.RightStick;
    public double SensitivityX { get; set; } = 1.0;
    public double SensitivityY { get; set; } = 1.0;
    public double Deadzone { get; set; } = 0.03;
    public bool InvertX { get; set; } = false;
    public bool InvertY { get; set; } = false;
}
