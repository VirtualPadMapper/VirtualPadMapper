using VirtualPadMapper.Models;
using VirtualPadMapper.Services;
using VirtualPadMapper.ViewModels;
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

    [Fact]
    public void InputHookService_TryCompleteCapture_CapturesOnceAndIgnoresDuplicates()
    {
        using var hooks = new InputHookService();
        var captured = new List<InputSource>();
        hooks.StartCapture(src => captured.Add(src));

        var keyG = InputSource.FromKey(0x47);
        Assert.True(hooks.TryCompleteCapture(keyG));
        Assert.False(hooks.TryCompleteCapture(InputSource.FromKey(0x48)));
        Assert.Single(captured);
        Assert.Equal(keyG, captured[0]);
    }

    [Fact]
    public void InputHookService_ShouldIgnoreMouseCapture_RespectsDebounceAndExcludeRect()
    {
        // Within 150ms post-click debounce -> ignored
        Assert.True(InputHookService.ShouldIgnoreMouseCapture(
            500, 500, nowTickMs: 1100, captureStartedTickMs: 1000,
            excludeLeft: null, excludeTop: null, excludeRight: null, excludeBottom: null));

        // After debounce, inside Cancel button exclude rect -> ignored
        Assert.True(InputHookService.ShouldIgnoreMouseCapture(
            150, 220, nowTickMs: 1300, captureStartedTickMs: 1000,
            excludeLeft: 100, excludeTop: 200, excludeRight: 200, excludeBottom: 250));

        // After debounce, outside exclude rect -> allowed
        Assert.False(InputHookService.ShouldIgnoreMouseCapture(
            350, 400, nowTickMs: 1300, captureStartedTickMs: 1000,
            excludeLeft: 100, excludeTop: 200, excludeRight: 200, excludeBottom: 250));
    }

    [Fact]
    public void MainViewModel_BindingModeOptions_HaveClearLabelsAndDescriptions()
    {
        using var vm = new MainViewModel();
        Assert.Equal(3, vm.BindingModeOptions.Count);

        var hold = vm.BindingModeOptions.Single(o => o.Mode == BindingMode.Hold);
        var toggle = vm.BindingModeOptions.Single(o => o.Mode == BindingMode.Toggle);
        var turbo = vm.BindingModeOptions.Single(o => o.Mode == BindingMode.Turbo);

        Assert.Equal("Press & Hold", hold.Label);
        Assert.Equal("Latch On/Off (Toggle)", toggle.Label);
        Assert.Equal("Rapid Fire (Turbo)", turbo.Label);
        Assert.False(string.IsNullOrWhiteSpace(hold.Description));
        Assert.False(string.IsNullOrWhiteSpace(toggle.Description));
        Assert.False(string.IsNullOrWhiteSpace(turbo.Description));
    }

    [Fact]
    public void MainViewModel_BindGuideFromDiagram_CapturesKeyWithoutToggleModeTriggeringCapture()
    {
        var previousContext = SynchronizationContext.Current;
        SynchronizationContext.SetSynchronizationContext(null);
        try
        {
            using var vm = new MainViewModel();
            vm.BindTargetFromDiagram(GamepadTarget.Guide);

            Assert.True(vm.IsCapturing);
            Assert.True(vm.IsBindingCaptureActive);
            Assert.Equal(GamepadTarget.Guide, vm.CapturingDiagramTarget);

            Assert.True(vm.TryCompleteCaptureFromWpfKey(0x47)); // G
            Assert.False(vm.IsCapturing);
            Assert.False(vm.IsBindingCaptureActive);
            Assert.Null(vm.CapturingDiagramTarget);

            var guideRow = vm.Mappings.FirstOrDefault(m => m.Target == GamepadTarget.Guide && !m.ShiftLayerOnly);
            Assert.NotNull(guideRow);
            Assert.Equal(InputSource.FromKey(0x47), guideRow.Source);

            guideRow.Mode = BindingMode.Toggle;
            Assert.Equal(BindingMode.Toggle, guideRow.Mode);
            Assert.False(vm.IsCapturing);
        }
        finally
        {
            SynchronizationContext.SetSynchronizationContext(previousContext);
        }
    }

    [Theory]
    [InlineData(0x5B, "LWin")]
    [InlineData(0x5C, "RWin")]
    [InlineData(0x5D, "Apps / Menu")]
    [InlineData(0x2C, "PrintScreen")]
    [InlineData(0x90, "NumLock")]
    [InlineData(0x91, "ScrollLock")]
    [InlineData(0x6B, "Num +")]
    public void InputSource_GetKeyName_SupportsExtendedKeys(int vk, string expectedName)
    {
        Assert.Equal(expectedName, InputSource.GetKeyName(vk));
    }
}
