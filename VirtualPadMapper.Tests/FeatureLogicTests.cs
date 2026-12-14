using System.IO;
using VirtualPadMapper.Controls;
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

    [Fact]
    public void RemapProfile_RaisesPropertyChangedForNameAndDisplayLabel()
    {
        var profile = new RemapProfile();
        var changed = new List<string?>();
        profile.PropertyChanged += (_, e) => changed.Add(e.PropertyName);

        profile.Name = "Sniper";
        profile.QuickSwitchFunctionKey = 3;

        Assert.Contains(nameof(RemapProfile.Name), changed);
        Assert.Contains(nameof(RemapProfile.QuickSwitchFunctionKey), changed);
        Assert.Contains(nameof(RemapProfile.DisplayLabel), changed);
        Assert.Equal("[F3] Sniper", profile.DisplayLabel);
    }

    [Fact]
    public void MainViewModel_DuplicateProfile_DeepClonesAndAssignsUniqueCopyName()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), $"vpm_test_{Guid.NewGuid():N}");
        var previousContext = SynchronizationContext.Current;
        SynchronizationContext.SetSynchronizationContext(null);
        try
        {
            using var vm = new MainViewModel(tempDir);
            var original = vm.SelectedProfile;
            vm.MouseSensitivityX = 2.4;
            vm.SelectedQuickSwitchSlot = 1;
            vm.SaveProfileCommand.Execute(null);

            int initialCount = vm.Profiles.Count;
            vm.DuplicateProfileCommand.Execute(null);

            Assert.Equal(initialCount + 1, vm.Profiles.Count);
            Assert.NotSame(original, vm.SelectedProfile);
            Assert.Equal($"{original.Name} (Copy)", vm.SelectedProfile.Name);
            Assert.Equal(2.4, vm.MouseSensitivityX);
            Assert.Equal(0, vm.SelectedQuickSwitchSlot);
        }
        finally
        {
            SynchronizationContext.SetSynchronizationContext(previousContext);
            if (Directory.Exists(tempDir))
                Directory.Delete(tempDir, recursive: true);
        }
    }

    [Fact]
    public void MainViewModel_QuickSwitchSlot_ReassignsAndSwitchesProfiles()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), $"vpm_test_{Guid.NewGuid():N}");
        var previousContext = SynchronizationContext.Current;
        SynchronizationContext.SetSynchronizationContext(null);
        try
        {
            using var vm = new MainViewModel(tempDir);
            var first = vm.SelectedProfile;
            vm.SelectedQuickSwitchSlot = 2;

            vm.DuplicateProfileCommand.Execute(null);
            var second = vm.SelectedProfile;
            vm.SelectedQuickSwitchSlot = 2; // Steals F2 cleanly from first profile

            Assert.Null(first.QuickSwitchFunctionKey);
            Assert.Equal(2, second.QuickSwitchFunctionKey);

            first.QuickSwitchFunctionKey = 1;
            Assert.True(vm.SwitchProfileByFunctionKey(1));
            Assert.Same(first, vm.SelectedProfile);
            Assert.True(vm.SwitchProfileByFunctionKey(2));
            Assert.Same(second, vm.SelectedProfile);
        }
        finally
        {
            SynchronizationContext.SetSynchronizationContext(previousContext);
            if (Directory.Exists(tempDir))
                Directory.Delete(tempDir, recursive: true);
        }
    }

    [Fact]
    public void AimTestPad_CurveDragMath_ComputesAndClampsValues()
    {
        // Floor handle at bottom (y=150) => 0%, at mid-height (y=75) => 0.50, above mid => clamped 0.50
        Assert.Equal(0.0, AimTestPad.ComputeAntiDeadzoneFromCanvasY(150, 150));
        Assert.Equal(0.50, AimTestPad.ComputeAntiDeadzoneFromCanvasY(75, 150));
        Assert.Equal(0.50, AimTestPad.ComputeAntiDeadzoneFromCanvasY(10, 150));

        // Linear midpoint with adz=0 is yNorm=0.5 => y=75 => curve=1.0
        Assert.Equal(1.0, AimTestPad.ComputeResponseCurveFromCanvasPoint(75, 150, 0.0));
        // Lower midpoint (slower micro-aim, concave) => curve > 1.0
        Assert.True(AimTestPad.ComputeResponseCurveFromCanvasPoint(110, 150, 0.0) > 1.0);
        // Higher midpoint (snappier aim, convex) => curve < 1.0
        Assert.True(AimTestPad.ComputeResponseCurveFromCanvasPoint(40, 150, 0.0) < 1.0);
    }

    [Fact]
    public void MainViewModel_ManualMouseAimValues_ClampSafely()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), $"vpm_test_{Guid.NewGuid():N}");
        var previousContext = SynchronizationContext.Current;
        SynchronizationContext.SetSynchronizationContext(null);
        try
        {
            using var vm = new MainViewModel(tempDir);
            vm.MouseSensitivityX = 99.0;
            vm.MouseSensitivityY = -5.0;
            vm.MouseResponseCurve = 0.01;
            vm.MouseAntiDeadzonePercentValue = 25;
            vm.MouseSmoothing = 3.0;
            vm.MouseMaxDelta = 500.0;

            Assert.Equal(4.0, vm.MouseSensitivityX);
            Assert.Equal(0.2, vm.MouseSensitivityY);
            Assert.Equal(0.5, vm.MouseResponseCurve);
            Assert.Equal(0.25, vm.MouseAntiDeadzone);
            Assert.Equal(0.80, vm.MouseSmoothing);
            Assert.Equal(120.0, vm.MouseMaxDelta);
        }
        finally
        {
            SynchronizationContext.SetSynchronizationContext(previousContext);
            if (Directory.Exists(tempDir))
                Directory.Delete(tempDir, recursive: true);
        }
    }

    [Fact]
    public void MainViewModel_DeleteProfile_RemovesFromDiskAndRegeneratesLastFallback()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), $"vpm_test_{Guid.NewGuid():N}");
        var previousContext = SynchronizationContext.Current;
        SynchronizationContext.SetSynchronizationContext(null);
        try
        {
            using var vm = new MainViewModel(tempDir);
            vm.DuplicateProfileCommand.Execute(null);
            Assert.Equal(2, vm.Profiles.Count);

            string copyName = vm.SelectedProfile.Name;
            string copyPath = Path.Combine(tempDir, $"{copyName}.json");
            Assert.True(File.Exists(copyPath));

            vm.DeleteProfileCommand.Execute(null);
            Assert.Single(vm.Profiles);
            Assert.False(File.Exists(copyPath));

            // Deleting the last profile creates a fresh Default FPS fallback.
            vm.DeleteProfileCommand.Execute(null);
            Assert.Single(vm.Profiles);
            Assert.Equal("Default FPS", vm.SelectedProfile.Name);
        }
        finally
        {
            SynchronizationContext.SetSynchronizationContext(previousContext);
            if (Directory.Exists(tempDir))
                Directory.Delete(tempDir, recursive: true);
        }
    }

    [Fact]
    public void StartHotkeyConfig_DisplayAndMatching_WorkAsExpected()
    {
        var cfg = new StartHotkeyConfig();
        Assert.Equal("Ctrl + Alt + Home", cfg.DisplayName);

        Assert.True(InputHookService.MatchesHotkey(0x24, cfg.VirtualKeyCode, cfg.RequireCtrl, cfg.RequireAlt, cfg.RequireShift,
            ctrlDown: true, altDown: true, shiftDown: false));
        Assert.False(InputHookService.MatchesHotkey(0x24, cfg.VirtualKeyCode, cfg.RequireCtrl, cfg.RequireAlt, cfg.RequireShift,
            ctrlDown: false, altDown: true, shiftDown: false));

        cfg.Enabled = false;
        Assert.Equal("Disabled", cfg.DisplayName);
    }
}
