namespace VirtualPadMapper.Services;

/// <summary>
/// Pure angular math helper for selecting a slice in the on-screen radial pie menu.
/// </summary>
public static class RadialSectorCalculator
{
    /// <summary>
    /// Returns -1 if inside the center deadzone, or the slice index [0..sliceCount-1] clockwise starting from 12 o'clock.
    /// </summary>
    public static int GetSelectedSector(double dx, double dy, double centerDeadzoneRadius, int sliceCount)
    {
        if (sliceCount <= 0)
            return -1;

        double dist = Math.Sqrt(dx * dx + dy * dy);
        if (dist < centerDeadzoneRadius)
            return -1;

        // Angle clockwise from top (12 o'clock: dx=0, dy<0 -> 0 degrees)
        double angleRad = Math.Atan2(dx, -dy);
        if (angleRad < 0)
            angleRad += 2.0 * Math.PI;

        double sectorSize = (2.0 * Math.PI) / sliceCount;
        double shifted = (angleRad + sectorSize * 0.5) % (2.0 * Math.PI);
        int index = (int)(shifted / sectorSize);
        return Math.Clamp(index, 0, sliceCount - 1);
    }
}
