using System.Buffers.Binary;
using System.IO;
using VirtualPadMapper.Models;
using VirtualPadMapper.Services;
using Xunit;

namespace VirtualPadMapper.Tests;

public class AdvancedFeaturesTests
{
    [Fact]
    public void ActivatorProcessor_HandlesSingleTapDoubleTapAndLongPress()
    {
        var proc = new ActivatorProcessor();
        var keyC = InputSource.FromKey(0x43);

        var singleTap = new MappingEntry(keyC, GamepadTarget.B, activator: ActivatorType.SingleTap);
        var doubleTap = new MappingEntry(keyC, GamepadTarget.Y, activator: ActivatorType.DoubleTap);
        var longPress = new MappingEntry(keyC, GamepadTarget.Guide, activator: ActivatorType.LongPress);

        // Quick tap: press at 1000, release at 1100 -> SingleTap fires pulse
        Assert.False(proc.Evaluate(singleTap, true, 1000));
        Assert.False(proc.Evaluate(longPress, true, 1000));
        Assert.True(proc.Evaluate(singleTap, false, 1100));
        Assert.False(proc.Evaluate(doubleTap, false, 1100));

        // Second press at 1200 (within 300ms) -> DoubleTap fires pulse
        Assert.True(proc.Evaluate(doubleTap, true, 1200));

        // Hold down for >= 350ms -> LongPress fires
        Assert.False(proc.Evaluate(longPress, true, 1400));
        Assert.True(proc.Evaluate(longPress, true, 1560));
    }

    [Fact]
    public void ComboRunner_ExecutesSimultaneousChordAndTimedMacro()
    {
        var runner = new ComboRunner();
        var keyF = InputSource.FromKey(0x46);
        var keyT = InputSource.FromKey(0x54);

        var chord = new ComboEntry
        {
            Name = "Chord",
            Trigger = keyF,
            SimultaneousChord = true,
            Steps = [new ComboStep(GamepadTarget.LeftBumper), new ComboStep(GamepadTarget.RightBumper)]
        };

        var macro = new ComboEntry
        {
            Name = "Macro",
            Trigger = keyT,
            SimultaneousChord = false,
            Steps =
            [
                new ComboStep(GamepadTarget.X, holdMs: 50, delayAfterMs: 30),
                new ComboStep(GamepadTarget.Y, holdMs: 50, delayAfterMs: 0)
            ]
        };

        var combos = new[] { chord, macro };

        // Chord active while F held
        var chordOut = runner.Evaluate(combos, new HashSet<InputSource> { keyF }, 1000).ToList();
        Assert.Contains(GamepadTarget.LeftBumper, chordOut);
        Assert.Contains(GamepadTarget.RightBumper, chordOut);

        // Timed macro triggered on T rising edge -> step 1 (X) at 1100
        var macroStep1 = runner.Evaluate(combos, new HashSet<InputSource> { keyT }, 1100).ToList();
        Assert.Contains(GamepadTarget.X, macroStep1);
        Assert.DoesNotContain(GamepadTarget.Y, macroStep1);

        // Gap between steps at 1160 -> neither X nor Y
        var macroGap = runner.Evaluate(combos, new HashSet<InputSource>(), 1160).ToList();
        Assert.Empty(macroGap);

        // Step 2 (Y) at 1190
        var macroStep2 = runner.Evaluate(combos, new HashSet<InputSource>(), 1190).ToList();
        Assert.Contains(GamepadTarget.Y, macroStep2);

        // Finished at 1250
        var macroDone = runner.Evaluate(combos, new HashSet<InputSource>(), 1250).ToList();
        Assert.Empty(macroDone);
    }

    [Fact]
    public void HidGyroParser_DecodesDualSenseUsbReportAndAppliesDeadzone()
    {
        byte[] report = new byte[64];
        report[0] = 0x01; // USB input report ID
        BinaryPrimitives.WriteInt16LittleEndian(report.AsSpan(16, 2), 4096);  // pitch (+0.25)
        BinaryPrimitives.WriteInt16LittleEndian(report.AsSpan(18, 2), -8192); // yaw (-0.50 -> inverted to +0.50)

        bool ok = HidGyroParser.TryParseSonyGyro(
            HidGyroParser.SonyVendorId,
            HidGyroParser.DualSenseProductId,
            report,
            out double yaw,
            out double pitch);

        Assert.True(ok);
        Assert.Equal(0.5, yaw, precision: 3);
        Assert.Equal(0.25, pitch, precision: 3);

        var settings = new GyroSettings { Deadzone = 0.05, SensitivityX = 1.5, SensitivityY = 1.0, InvertY = true };
        var (gx, gy) = HidGyroParser.ApplyGyroSettings(yaw, pitch, settings);
        Assert.Equal(0.75, gx, precision: 3);
        Assert.Equal(-0.25, gy, precision: 3);
    }

    [Fact]
    public void RadialSectorCalculator_ReturnsDeadzoneAndClockwiseSectors()
    {
        Assert.Equal(-1, RadialSectorCalculator.GetSelectedSector(5, 5, 20, 8));
        Assert.Equal(0, RadialSectorCalculator.GetSelectedSector(0, -50, 20, 8));   // 12 o'clock
        Assert.Equal(2, RadialSectorCalculator.GetSelectedSector(50, 0, 20, 8));    // 3 o'clock
        Assert.Equal(4, RadialSectorCalculator.GetSelectedSector(0, 50, 20, 8));    // 6 o'clock
        Assert.Equal(6, RadialSectorCalculator.GetSelectedSector(-50, 0, 20, 8));   // 9 o'clock
    }

    [Fact]
    public void ProfileStorage_RoundTripsAdvancedProfileSettings()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), "VirtualPadMapperAdvTests_" + Guid.NewGuid().ToString("N"));
        try
        {
            var storage = new ProfileStorageService(tempDir);
            var profile = RemapProfile.CreateDefaultFpsProfile();
            profile.Name = "Advanced Profile";
            profile.Overlay.AdvancedUiMode = true;
            profile.Direction = RemapDirection.PhysicalPadToKeyboardMouse;
            profile.StickKeyboard.RampUpMs = 120;
            profile.Mappings[0].Activator = ActivatorType.LongPress;
            profile.Mappings[0].TriggerDepth = 0.55;
            profile.Gyro.Enabled = true;
            profile.Gyro.Output = GyroOutputMode.MouseCursor;
            profile.RadialMenu.Enabled = true;
            profile.Combos.Add(new ComboEntry
            {
                Name = "Test Chord",
                SimultaneousChord = true,
                Steps = [new ComboStep(GamepadTarget.LeftBumper), new ComboStep(GamepadTarget.RightBumper)]
            });

            storage.SaveProfile(profile);
            var loaded = Assert.Single(storage.LoadAllProfiles());

            Assert.True(loaded.Overlay.AdvancedUiMode);
            Assert.Equal(RemapDirection.PhysicalPadToKeyboardMouse, loaded.Direction);
            Assert.Equal(120, loaded.StickKeyboard.RampUpMs);
            Assert.Equal(ActivatorType.LongPress, loaded.Mappings[0].Activator);
            Assert.Equal(0.55, loaded.Mappings[0].TriggerDepth, precision: 2);
            Assert.True(loaded.Gyro.Enabled);
            Assert.Equal(GyroOutputMode.MouseCursor, loaded.Gyro.Output);
            Assert.True(loaded.RadialMenu.Enabled);
            Assert.Single(loaded.Combos);
            Assert.Equal(2, loaded.Combos[0].Steps.Count);
        }
        finally
        {
            if (Directory.Exists(tempDir))
                Directory.Delete(tempDir, recursive: true);
        }
    }
}
