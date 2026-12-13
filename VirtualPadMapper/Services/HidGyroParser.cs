using System.Buffers.Binary;
using VirtualPadMapper.Models;

namespace VirtualPadMapper.Services;

/// <summary>
/// Parses DualShock 4 and DualSense USB/Bluetooth HID input reports for gyroscope angular velocity.
/// </summary>
public static class HidGyroParser
{
    public const ushort SonyVendorId = 0x054C;
    public const ushort DualShock4V1ProductId = 0x05C4;
    public const ushort DualShock4V2ProductId = 0x09CC;
    public const ushort DualSenseProductId = 0x0CE6;
    public const ushort DualSenseEdgeProductId = 0x0DF2;

    private const double RawGyroScale = 1.0 / 16384.0;

    public static bool TryParseSonyGyro(
        ushort vendorId,
        ushort productId,
        ReadOnlySpan<byte> report,
        out double yaw,
        out double pitch)
    {
        yaw = 0;
        pitch = 0;

        if (vendorId != SonyVendorId || report.Length < 24)
            return false;

        byte reportId = report[0];
        bool isDualSense = productId is DualSenseProductId or DualSenseEdgeProductId;
        bool isDs4 = productId is DualShock4V1ProductId or DualShock4V2ProductId;

        if (!isDualSense && !isDs4)
            return false;

        int gyroOffset;
        if (isDualSense)
        {
            // DualSense: USB Report 0x01 has gyro X/Y/Z starting at byte 16; BT Report 0x31 starts at byte 17.
            gyroOffset = reportId == 0x31 ? 17 : (reportId == 0x01 ? 16 : -1);
        }
        else
        {
            // DualShock 4: USB Report 0x01 has gyro X/Y/Z starting at byte 13; BT Report 0x11 starts at byte 15.
            gyroOffset = reportId == 0x11 ? 15 : (reportId == 0x01 ? 13 : -1);
        }

        if (gyroOffset < 0 || report.Length < gyroOffset + 6)
            return false;

        short gyroPitchRaw = BinaryPrimitives.ReadInt16LittleEndian(report.Slice(gyroOffset, 2));
        short gyroYawRaw = BinaryPrimitives.ReadInt16LittleEndian(report.Slice(gyroOffset + 2, 2));

        pitch = gyroPitchRaw * RawGyroScale;
        yaw = -gyroYawRaw * RawGyroScale;
        return true;
    }

    public static (double X, double Y) ApplyGyroSettings(double yaw, double pitch, GyroSettings settings)
    {
        double dz = Math.Clamp(settings.Deadzone, 0.0, 0.5);

        double outX = Math.Abs(yaw) < dz ? 0.0 : yaw * settings.SensitivityX * (settings.InvertX ? -1.0 : 1.0);
        double outY = Math.Abs(pitch) < dz ? 0.0 : pitch * settings.SensitivityY * (settings.InvertY ? -1.0 : 1.0);

        return (Math.Clamp(outX, -1.0, 1.0), Math.Clamp(outY, -1.0, 1.0));
    }
}
