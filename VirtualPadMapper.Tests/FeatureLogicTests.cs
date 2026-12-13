using VirtualPadMapper.Models;
using Xunit;

namespace VirtualPadMapper.Tests;

public class FeatureLogicTests
{
    [Fact]
    public void GamepadTargetLabels_ProvidesDualShock4TouchpadClick()
    {
        Assert.Equal("Touchpad Click", GamepadTargetLabels.GetLabel(GamepadTarget.TouchpadClick, ControllerType.DualShock4));
        Assert.Equal("Touchpad (DualShock)", GamepadTargetLabels.GetLabel(GamepadTarget.TouchpadClick, ControllerType.Xbox360));
    }

    [Fact]
    public void ControllerTypeLabels_ReturnsGenericXboxAndDualShock()
    {
        Assert.Equal("Xbox", ControllerTypeLabels.GetLabel(ControllerType.Xbox360));
        Assert.Equal("DualShock", ControllerTypeLabels.GetLabel(ControllerType.DualShock4));
    }

    [Fact]
    public void InputSource_WheelDisplayNames_AreFriendly()
    {
        Assert.Equal("Mouse Wheel Up", InputSource.FromMouse(MouseButtonKind.WheelUp).DisplayName);
        Assert.Equal("Mouse Wheel Down", InputSource.FromMouse(MouseButtonKind.WheelDown).DisplayName);
    }

    [Theory]
    [InlineData("XboxPcApp", "XboxPcApp, RemotePlay, Chiaki", true)]
    [InlineData("remoteplay.exe", "XboxPcApp, RemotePlay, Chiaki", true)]
    [InlineData("CHIAKI-NG", "XboxPcApp; chiaki-ng.exe", true)]
    [InlineData("chrome", "XboxPcApp, RemotePlay, Chiaki", false)]
    [InlineData("", "XboxPcApp", false)]
    public void WindowFocusSettings_MatchesProcess_HandlesExtensionsAndSeparators(
        string processName,
        string targetList,
        bool expected)
    {
        Assert.Equal(expected, WindowFocusSettings.MatchesProcess(processName, targetList));
    }
}
