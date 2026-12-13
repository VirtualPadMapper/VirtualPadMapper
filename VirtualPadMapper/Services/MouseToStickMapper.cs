using VirtualPadMapper.Models;

namespace VirtualPadMapper.Services;

/// <summary>
/// Converts raw relative mouse deltas into analog stick deflections with anti-deadzone compensation,
/// response curve shaping, exponential smoothing, and clean zero snapping.
/// </summary>
public sealed class MouseToStickMapper
{
    private readonly object _deltaLock = new();
    private int _pendingDx;
    private int _pendingDy;

    private double _velocityX;
    private double _velocityY;

    public void AddRawDelta(int dx, int dy)
    {
        if (dx == 0 && dy == 0) return;
        lock (_deltaLock)
        {
            _pendingDx += dx;
            _pendingDy += dy;
        }
    }

    public void Reset()
    {
        lock (_deltaLock)
        {
            _pendingDx = 0;
            _pendingDy = 0;
        }
        _velocityX = 0;
        _velocityY = 0;
    }

    public (double X, double Y) ComputeStick(MouseAimSettings settings, bool isAdsActive = false)
    {
        int dx, dy;
        lock (_deltaLock)
        {
            dx = _pendingDx;
            dy = _pendingDy;
            _pendingDx = 0;
            _pendingDy = 0;
        }

        double adsMultiplier = (isAdsActive && settings.AdsSensitivityEnabled)
            ? Math.Clamp(settings.AdsSensitivityMultiplier, 0.1, 2.0)
            : 1.0;

        // Moving mouse upward yields negative dy in screen/raw space, while +Y on gamepad stick is up.
        double rawX = dx * settings.SensitivityX * adsMultiplier;
        double rawY = (settings.InvertY ? dy : -dy) * settings.SensitivityY * adsMultiplier;

        double smoothing = Math.Clamp(settings.Smoothing, 0.0, 0.92);
        _velocityX = _velocityX * smoothing + rawX * (1.0 - smoothing);
        _velocityY = _velocityY * smoothing + rawY * (1.0 - smoothing);

        double threshold = Math.Max(0.01, settings.MinInputThreshold);
        double speed = Math.Sqrt(_velocityX * _velocityX + _velocityY * _velocityY);
        if (speed < threshold && dx == 0 && dy == 0)
        {
            _velocityX = 0;
            _velocityY = 0;
            return (0.0, 0.0);
        }

        double maxDelta = Math.Max(1.0, settings.MaxDeltaForFullDeflection);
        double normX = _velocityX / maxDelta;
        double normY = _velocityY / maxDelta;

        double curve = Math.Clamp(settings.ResponseCurve, 0.25, 3.0);
        double antiDeadzone = Math.Clamp(settings.AntiDeadzone, 0.0, 0.70);

        if (settings.DeadzoneShape == DeadzoneShape.Circular)
        {
            double mag = Math.Sqrt(normX * normX + normY * normY);
            if (mag < 1e-6)
                return (0.0, 0.0);

            double clampedMag = Math.Min(1.0, mag);
            double curvedMag = Math.Pow(clampedMag, curve);
            double compensatedMag = antiDeadzone + curvedMag * (1.0 - antiDeadzone);
            compensatedMag = Math.Clamp(compensatedMag, 0.0, 1.0);

            double scale = compensatedMag / mag;
            return (Math.Clamp(normX * scale, -1.0, 1.0), Math.Clamp(normY * scale, -1.0, 1.0));
        }

        // Axial anti-deadzone compensation
        double outX = ApplyAxialAntiDeadzone(normX, curve, antiDeadzone);
        double outY = ApplyAxialAntiDeadzone(normY, curve, antiDeadzone);
        return (outX, outY);
    }

    private static double ApplyAxialAntiDeadzone(double value, double curve, double antiDeadzone)
    {
        double abs = Math.Abs(value);
        if (abs < 1e-6)
            return 0.0;

        double clamped = Math.Min(1.0, abs);
        double curved = Math.Pow(clamped, curve);
        double compensated = Math.Clamp(antiDeadzone + curved * (1.0 - antiDeadzone), 0.0, 1.0);
        return Math.CopySign(compensated, value);
    }
}
