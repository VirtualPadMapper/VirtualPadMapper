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
            profile.ToggleHotkey.AllowAltTab = false;

            storage.SaveProfile(profile);
            var loaded = storage.LoadAllProfiles();

            var match = Assert.Single(loaded);
            Assert.Equal("PS Remote Play Test", match.Name);
            Assert.Equal(ControllerType.DualShock4, match.ControllerType);
            Assert.Equal(0.24, match.MouseAim.AntiDeadzone, precision: 3);
            Assert.Equal(DeadzoneShape.Axial, match.MouseAim.DeadzoneShape);
            Assert.False(match.ToggleHotkey.AllowAltTab);
            Assert.Equal(profile.Mappings.Count, match.Mappings.Count);
        }
        finally
        {
            if (Directory.Exists(tempDir))
                Directory.Delete(tempDir, recursive: true);
        }
    }
}
