using VirtualPadMapper.Models;
using VirtualPadMapper.Services;
using Xunit;

namespace VirtualPadMapper.Tests;

public class MouseToStickMapperTests
{
    private static MouseAimSettings CreateSettings(
        DeadzoneShape shape = DeadzoneShape.Circular,
        double antiDeadzone = 0.20,
        bool invertY = false) => new()
    {
        Enabled = true,
        SensitivityX = 1.0,
        SensitivityY = 1.0,
        AntiDeadzone = antiDeadzone,
        DeadzoneShape = shape,
        ResponseCurve = 1.0,
        Smoothing = 0.0,
        MinInputThreshold = 0.2,
        MaxDeltaForFullDeflection = 40.0,
        InvertY = invertY
    };

    [Fact]
    public void ZeroInput_ReturnsOrigin()
    {
        var mapper = new MouseToStickMapper();
        var settings = CreateSettings();

        var (x, y) = mapper.ComputeStick(settings);

        Assert.Equal(0.0, x);
        Assert.Equal(0.0, y);
    }

    [Fact]
    public void SmallDelta_Circular_JumpsPastAntiDeadzone()
    {
        var mapper = new MouseToStickMapper();
        var settings = CreateSettings(DeadzoneShape.Circular, antiDeadzone: 0.22);

        mapper.AddRawDelta(2, -1);
        var (x, y) = mapper.ComputeStick(settings);

        double mag = Math.Sqrt(x * x + y * y);
        Assert.True(mag > 0.22, $"Expected magnitude > 0.22 to clear deadzone, got {mag}");
        Assert.True(x > 0, "Positive dx should produce positive stick X.");
        Assert.True(y > 0, "Negative raw dy (mouse up) should produce positive stick Y.");
    }

    [Fact]
    public void SmallDelta_Axial_JumpsBothAxesPastAntiDeadzone()
    {
        var mapper = new MouseToStickMapper();
        var settings = CreateSettings(DeadzoneShape.Axial, antiDeadzone: 0.25);

        mapper.AddRawDelta(1, -1);
        var (x, y) = mapper.ComputeStick(settings);

        Assert.True(x > 0.25, $"Expected X > 0.25, got {x}");
        Assert.True(y > 0.25, $"Expected Y > 0.25, got {y}");
    }

    [Fact]
    public void LargeDelta_ClampsMagnitudeToOne()
    {
        var mapper = new MouseToStickMapper();
        var settings = CreateSettings(DeadzoneShape.Circular, antiDeadzone: 0.18);

        mapper.AddRawDelta(500, 500);
        var (x, y) = mapper.ComputeStick(settings);

        double mag = Math.Sqrt(x * x + y * y);
        Assert.InRange(mag, 0.99, 1.0001);
    }

    [Fact]
    public void InvertY_FlipsVerticalDirection()
    {
        var mapperNormal = new MouseToStickMapper();
        var mapperInverted = new MouseToStickMapper();

        mapperNormal.AddRawDelta(0, -10);
        mapperInverted.AddRawDelta(0, -10);

        var (_, normalY) = mapperNormal.ComputeStick(CreateSettings(invertY: false));
        var (_, invertedY) = mapperInverted.ComputeStick(CreateSettings(invertY: true));

        Assert.True(normalY > 0);
        Assert.True(invertedY < 0);
        Assert.Equal(normalY, -invertedY, precision: 5);
    }

    [Fact]
    public void IdleTicksWithSmoothing_DecayToZero()
    {
        var mapper = new MouseToStickMapper();
        var settings = CreateSettings();
        settings.Smoothing = 0.5;

        mapper.AddRawDelta(10, 0);
        var (firstX, _) = mapper.ComputeStick(settings);
        Assert.True(firstX > 0);

        double x = firstX;
        for (int i = 0; i < 30; i++)
        {
            (x, _) = mapper.ComputeStick(settings);
        }

        Assert.Equal(0.0, x);
    }

    [Fact]
    public void AdsSensitivityMultiplier_ReducesDeflectionWhenAdsActive()
    {
        var settings = CreateSettings(antiDeadzone: 0.0);
        settings.AdsSensitivityEnabled = true;
        settings.AdsSensitivityMultiplier = 0.5;

        var hipMapper = new MouseToStickMapper();
        var adsMapper = new MouseToStickMapper();

        hipMapper.AddRawDelta(20, 0);
        adsMapper.AddRawDelta(20, 0);

        var (hipX, _) = hipMapper.ComputeStick(settings, isAdsActive: false);
        var (adsX, _) = adsMapper.ComputeStick(settings, isAdsActive: true);

        Assert.Equal(0.5, hipX, precision: 4);
        Assert.Equal(0.25, adsX, precision: 4);
    }
}
