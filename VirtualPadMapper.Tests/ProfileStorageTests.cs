using System.IO;
using VirtualPadMapper.Models;
using VirtualPadMapper.Services;
using Xunit;

namespace VirtualPadMapper.Tests;

public class ProfileStorageTests
{
    [Fact]
    public void DefaultFpsProfile_MapsRToXAndHasSafeHotkey()
    {
        var profile = RemapProfile.CreateDefaultFpsProfile();

        var rMapping = profile.Mappings.FirstOrDefault(m =>
            m.Source.Kind == InputKind.Keyboard && m.Source.VirtualKeyCode == 0x52);

        Assert.NotNull(rMapping);
        Assert.Equal(GamepadTarget.X, rMapping!.Target);
        Assert.True(rMapping.SuppressOriginal);
        Assert.Equal("Ctrl + Alt + End", profile.ToggleHotkey.DisplayName);
        Assert.True(profile.ToggleHotkey.AutoDisableOnDesktopSwitch);
        Assert.True(profile.ToggleHotkey.AllowAltTab);
    }

    [Fact]
    public void ProfileStorage_RoundTripsJsonWithoutLoss()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), "VirtualPadMapperTests_" + Guid.NewGuid().ToString("N"));
        try
        {
            var storage = new ProfileStorageService(tempDir);
            var profile = RemapProfile.CreateDefaultFpsProfile();
            profile.Name = "PS Remote Play Test";
            profile.ControllerType = ControllerType.DualShock4;
            profile.MouseAim.AntiDeadzone = 0.24;
            profile.MouseAim.DeadzoneShape = DeadzoneShape.Axial;
            profile.MouseAim.AdsSensitivityEnabled = true;
            profile.MouseAim.AdsSensitivityMultiplier = 0.55;
            profile.ToggleHotkey.AllowAltTab = false;
            profile.ShiftModifierSource = InputSource.FromMouse(MouseButtonKind.XButton1);
            profile.FocusSettings.AutoPauseWhenUnfocused = true;
            profile.FocusSettings.TargetProcessNames = "RemotePlay, Chiaki";
            profile.Overlay.ShowHudOverlay = false;
            profile.Overlay.MinimizeToTray = false;
            profile.Mappings.Add(new MappingEntry(
                InputSource.FromMouse(MouseButtonKind.WheelUp),
                GamepadTarget.TouchpadClick,
                suppressOriginal: true,
                mode: BindingMode.Turbo,
                turboRateHz: 14,
                shiftLayerOnly: true));

            storage.SaveProfile(profile);
            var loaded = storage.LoadAllProfiles();

            var match = Assert.Single(loaded);
            Assert.Equal("PS Remote Play Test", match.Name);
            Assert.Equal(ControllerType.DualShock4, match.ControllerType);
            Assert.Equal(0.24, match.MouseAim.AntiDeadzone, precision: 3);
            Assert.Equal(DeadzoneShape.Axial, match.MouseAim.DeadzoneShape);
            Assert.Equal(0.55, match.MouseAim.AdsSensitivityMultiplier, precision: 3);
            Assert.False(match.ToggleHotkey.AllowAltTab);
            Assert.Equal(InputSource.FromMouse(MouseButtonKind.XButton1), match.ShiftModifierSource);
            Assert.True(match.FocusSettings.AutoPauseWhenUnfocused);
            Assert.Equal("RemotePlay, Chiaki", match.FocusSettings.TargetProcessNames);
            Assert.False(match.Overlay.ShowHudOverlay);
            Assert.False(match.Overlay.MinimizeToTray);
            Assert.Equal(profile.Mappings.Count, match.Mappings.Count);

            var wheelMapping = match.Mappings.Last();
            Assert.Equal(MouseButtonKind.WheelUp, wheelMapping.Source.MouseButton);
            Assert.Equal(GamepadTarget.TouchpadClick, wheelMapping.Target);
            Assert.Equal(BindingMode.Turbo, wheelMapping.Mode);
            Assert.Equal(14, wheelMapping.TurboRateHz);
            Assert.True(wheelMapping.ShiftLayerOnly);
        }
        finally
        {
            if (Directory.Exists(tempDir))
                Directory.Delete(tempDir, recursive: true);
        }
    }
}
