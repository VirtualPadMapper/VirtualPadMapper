using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Input;
using Microsoft.Win32;
using VirtualPadMapper.Models;
using VirtualPadMapper.Services;

namespace VirtualPadMapper.ViewModels;

public sealed record KeyOption(int VirtualKeyCode, string Label)
{
    public override string ToString() => Label;
}

public sealed record ControllerTypeOption(ControllerType Type, string Label)
{
    public override string ToString() => Label;
}

public sealed record DirectionOption(RemapDirection Direction, string Label)
{
    public override string ToString() => Label;
}

public sealed record BindingModeOption(BindingMode Mode, string Label, string Description)
{
    public override string ToString() => Label;
}

public sealed record QuickSwitchSlotOption(int Slot, string Label)
{
    public override string ToString() => Label;
}

public sealed class ShiftModifierOption : IEquatable<ShiftModifierOption>
{
    public InputSource? Source { get; }
    public string Label { get; }

    public ShiftModifierOption(InputSource? source, string label)
    {
        Source = source;
        Label = label;
    }

    public bool Equals(ShiftModifierOption? other) =>
        other is not null && Equals(Source, other.Source);

    public override bool Equals(object? obj) => Equals(obj as ShiftModifierOption);
    public override int GetHashCode() => Source?.GetHashCode() ?? 0;
    public override string ToString() => Label;
}

public sealed class MainViewModel : INotifyPropertyChanged, IDisposable
{
    private readonly RemapEngine _engine = new();
    private readonly ProfileStorageService _storage;
    private readonly SynchronizationContext? _uiContext;
    private readonly Dictionary<RemapProfile, string> _persistedProfileNames = new(ReferenceEqualityComparer.Instance);

    private RemapProfile _currentProfile = RemapProfile.CreateDefaultFpsProfile();
    private MappingRowViewModel? _capturingRow;
    private GamepadTarget? _capturingTargetFromDiagram;
    private bool _isAddingNewMapping;
    private bool _isDeviceDetecting;
    private long _lastCaptureCompletedTickMs;

    private bool _isActive;
    private bool _isPausedByFocus;
    private bool _isAdsActive;
    private bool _isShiftLayerActive;
    private bool _isCapturing;
    private string _captureBannerText = string.Empty;
    private string _statusMessage = "Ready";
    private bool _isDriverInstalled;
    private string _driverStatusText = "Checking ViGEmBus driver...";

    private double _leftStickX;
    private double _leftStickY;
    private double _rightStickX;
    private double _rightStickY;
    private byte _leftTrigger;
    private byte _rightTrigger;
    private string _activeButtonsSummary = "None";
    private IReadOnlyCollection<GamepadTarget> _activeTargets = Array.Empty<GamepadTarget>();
    private int _mouseAimVersion;
    private string? _selectedRunningProcess;
    private ComboEntry? _selectedCombo;

    public ObservableCollection<RemapProfile> Profiles { get; } = [];
    public ObservableCollection<MappingRowViewModel> Mappings { get; } = [];
    public ObservableCollection<InputSource> InputSourceOptions { get; } = [];
    public ObservableCollection<TargetOption> TargetOptions { get; } = [];
    public ObservableCollection<string> ActivityLog { get; } = [];
    public ObservableCollection<string> RunningProcesses { get; } = [];
    public ObservableCollection<ComboEntry> Combos { get; } = [];
    public ObservableCollection<ComboStep> SelectedComboSteps { get; } = [];
    public ObservableCollection<GamepadToKbmEntry> PadToKbmBindings { get; } = [];
    public ObservableCollection<PadToPadOverride> PadToPadOverrides { get; } = [];
    public ObservableCollection<RadialSlice> RadialSlices { get; } = [];
    public ObservableCollection<InputDeviceInfo> Keyboards { get; } = [];
    public ObservableCollection<InputDeviceInfo> Mice { get; } = [];
    public ObservableCollection<InputDeviceInfo> HidGamepads { get; } = [];
    public ObservableCollection<XInputSlotOption> XInputSlots { get; } = [];

    public IReadOnlyList<ControllerTypeOption> ControllerTypeOptions { get; } =
    [
        new(ControllerType.Xbox360, "Xbox"),
        new(ControllerType.DualShock4, "DualShock")
    ];
    public IReadOnlyList<DirectionOption> DirectionOptions { get; } =
    [
        new(RemapDirection.KeyboardMouseToVirtualPad, "Keyboard & Mouse → Virtual Pad"),
        new(RemapDirection.PhysicalPadToKeyboardMouse, "Physical Controller → Keyboard & Mouse"),
        new(RemapDirection.PhysicalPadToVirtualPad, "Physical Controller → Virtual Pad")
    ];
    public IReadOnlyList<ControllerType> ControllerTypes { get; } = [ControllerType.Xbox360, ControllerType.DualShock4];
    public IReadOnlyList<DeadzoneShape> DeadzoneShapes { get; } = [DeadzoneShape.Circular, DeadzoneShape.Axial];
    public IReadOnlyList<StickTarget> StickTargets { get; } = [StickTarget.RightStick, StickTarget.LeftStick];
    public IReadOnlyList<BindingMode> BindingModes { get; } = [BindingMode.Hold, BindingMode.Toggle, BindingMode.Turbo];
    public IReadOnlyList<BindingModeOption> BindingModeOptions { get; } =
    [
        new(BindingMode.Hold, "Press & Hold",
            "Active only while you hold the key or button down; releases as soon as you let go (normal button behavior)."),
        new(BindingMode.Toggle, "Latch On/Off (Toggle)",
            "Tap once to keep the virtual button held ON; tap a second time to release it (useful for sprint, crouch, or ADS)."),
        new(BindingMode.Turbo, "Rapid Fire (Turbo)",
            "Repeatedly presses and releases the virtual button at the Hz speed while you hold the key down.")
    ];
    public IReadOnlyList<ActivatorType> ActivatorTypes { get; } = [ActivatorType.Normal, ActivatorType.SingleTap, ActivatorType.DoubleTap, ActivatorType.LongPress];
    public IReadOnlyList<GyroActivationMode> GyroActivationModes { get; } = [GyroActivationMode.Always, GyroActivationMode.HoldLeftTrigger, GyroActivationMode.HoldCustomKey];
    public IReadOnlyList<GyroOutputMode> GyroOutputModes { get; } = [GyroOutputMode.RightStick, GyroOutputMode.MouseCursor];

    public IReadOnlyList<ShiftModifierOption> ShiftModifierOptions { get; } =
    [
        new(null, "None (Disabled)"),
        new(InputSource.FromMouse(MouseButtonKind.XButton1), "Mouse 4 (Back)"),
        new(InputSource.FromMouse(MouseButtonKind.XButton2), "Mouse 5 (Forward)"),
        new(InputSource.FromKey(0xA4), "Left Alt"),
        new(InputSource.FromKey(0xA5), "Right Alt"),
        new(InputSource.FromKey(0xA2), "Left Ctrl"),
        new(InputSource.FromKey(0xA0), "Left Shift"),
        new(InputSource.FromKey(0x14), "CapsLock"),
        new(InputSource.FromKey(0x09), "Tab")
    ];

    public IReadOnlyList<KeyOption> HotkeyChoices { get; } =
    [
        new(0x23, "End"),
        new(0x24, "Home"),
        new(0x2D, "Insert"),
        new(0x08, "Backspace"),
        new(0x21, "PageUp"),
        new(0x22, "PageDown"),
        new(0x7B, "F12"),
        new(0x7A, "F11"),
        new(0x79, "F10"),
        new(0x78, "F9"),
        new(0x13, "Pause"),
        new(0x2E, "Delete"),
        new(0x58, "X"),
        new(0x5A, "Z")
    ];

    public IReadOnlyList<KeyOption> WalkModifierChoices { get; } =
    [
        new(0, "None (Always 100%)"),
        new(0xA4, "Left Alt"),
        new(0xA2, "Left Ctrl"),
        new(0xA0, "Left Shift"),
        new(0x14, "CapsLock")
    ];

    public IReadOnlyList<QuickSwitchSlotOption> QuickSwitchSlotOptions { get; } =
    [
        new(0, "None"),
        new(1, "F1"),
        new(2, "F2"),
        new(3, "F3"),
        new(4, "F4"),
        new(5, "F5"),
        new(6, "F6"),
        new(7, "F7"),
        new(8, "F8")
    ];

    public event Action? BindingsChanged;
    public event Action? OverlayConfigChanged;
    public event Action? ProfilesListChanged;
    public event Action? RadialMenuOpenRequested;
    public event Action? RadialMenuCloseRequested;
    public event Action? PreviewRadialMenuRequested;

    public ICommand ToggleRemappingCommand { get; }
    public ICommand AddMappingCommand { get; }
    public ICommand RebindMappingCommand { get; }
    public ICommand RemoveMappingCommand { get; }
    public ICommand CancelCaptureCommand { get; }
    public ICommand ResetFpsDefaultsCommand { get; }
    public ICommand SaveProfileCommand { get; }
    public ICommand NewProfileCommand { get; }
    public ICommand DuplicateProfileCommand { get; }
    public ICommand DeleteProfileCommand { get; }
    public ICommand ImportProfileCommand { get; }
    public ICommand ExportProfileCommand { get; }
    public ICommand RefreshDriverCommand { get; }
    public ICommand InstallDriverCommand { get; }
    public ICommand RefreshProcessesCommand { get; }
    public ICommand AddTargetProcessCommand { get; }
    public ICommand PresetCtrlAltEndCommand { get; }
    public ICommand PresetCtrlAltBackspaceCommand { get; }
    public ICommand PresetF12Command { get; }
    public ICommand PresetStartCtrlAltHomeCommand { get; }
    public ICommand PresetStartCtrlAltInsertCommand { get; }
    public ICommand PresetStartF11Command { get; }
    public ICommand AddComboCommand { get; }
    public ICommand RemoveComboCommand { get; }
    public ICommand AddChordPresetCommand { get; }
    public ICommand AddComboPresetCommand { get; }
    public ICommand AddComboStepCommand { get; }
    public ICommand RemoveComboStepCommand { get; }
    public ICommand AddPadToKbmCommand { get; }
    public ICommand RemovePadToKbmCommand { get; }
    public ICommand AddPadOverrideCommand { get; }
    public ICommand RemovePadOverrideCommand { get; }
    public ICommand AddRadialSliceCommand { get; }
    public ICommand RemoveRadialSliceCommand { get; }
    public ICommand PreviewRadialMenuCommand { get; }
    public ICommand RefreshDevicesCommand { get; }
    public ICommand DetectKeyboardCommand { get; }
    public ICommand DetectMouseCommand { get; }
    public ICommand DetectHidGamepadCommand { get; }

    public MainViewModel() : this(null)
    {
    }

    public MainViewModel(string? profilesDirectory)
    {
        _storage = new ProfileStorageService(profilesDirectory);
        _uiContext = SynchronizationContext.Current;

        ToggleRemappingCommand = new RelayCommand(ToggleRemapping);
        AddMappingCommand = new RelayCommand(BeginAddMapping);
        RebindMappingCommand = new RelayCommand(p => BeginRebind(p as MappingRowViewModel));
        RemoveMappingCommand = new RelayCommand(p => RemoveMapping(p as MappingRowViewModel));
        CancelCaptureCommand = new RelayCommand(CancelCapture);
        ResetFpsDefaultsCommand = new RelayCommand(ResetToFpsDefaults);
        SaveProfileCommand = new RelayCommand(SaveCurrentProfile);
        NewProfileCommand = new RelayCommand(CreateNewProfile);
        DuplicateProfileCommand = new RelayCommand(DuplicateCurrentProfile);
        DeleteProfileCommand = new RelayCommand(DeleteCurrentProfile);
        ImportProfileCommand = new RelayCommand(ImportProfile);
        ExportProfileCommand = new RelayCommand(ExportProfile);
        RefreshDriverCommand = new RelayCommand(RefreshDriverStatus);
        InstallDriverCommand = new RelayCommand(OpenViGEmDownload);
        RefreshProcessesCommand = new RelayCommand(RefreshRunningProcesses);
        AddTargetProcessCommand = new RelayCommand(AddSelectedProcessToTargets);

        PresetCtrlAltEndCommand = new RelayCommand(() => ApplyHotkeyPreset(true, true, false, 0x23));
        PresetCtrlAltBackspaceCommand = new RelayCommand(() => ApplyHotkeyPreset(true, true, false, 0x08));
        PresetF12Command = new RelayCommand(() => ApplyHotkeyPreset(false, false, false, 0x7B));

        PresetStartCtrlAltHomeCommand = new RelayCommand(() => ApplyStartHotkeyPreset(true, true, false, 0x24));
        PresetStartCtrlAltInsertCommand = new RelayCommand(() => ApplyStartHotkeyPreset(true, true, false, 0x2D));
        PresetStartF11Command = new RelayCommand(() => ApplyStartHotkeyPreset(false, false, false, 0x7A));

        AddComboCommand = new RelayCommand(AddCombo);
        RemoveComboCommand = new RelayCommand(p => RemoveCombo(p as ComboEntry));
        AddChordPresetCommand = new RelayCommand(AddChordPreset);
        AddComboPresetCommand = new RelayCommand(AddComboPreset);
        AddComboStepCommand = new RelayCommand(AddComboStep);
        RemoveComboStepCommand = new RelayCommand(p => RemoveComboStep(p as ComboStep));

        AddPadToKbmCommand = new RelayCommand(AddPadToKbmBinding);
        RemovePadToKbmCommand = new RelayCommand(p => RemovePadToKbmBinding(p as GamepadToKbmEntry));
        AddPadOverrideCommand = new RelayCommand(AddPadOverride);
        RemovePadOverrideCommand = new RelayCommand(p => RemovePadOverride(p as PadToPadOverride));

        AddRadialSliceCommand = new RelayCommand(AddRadialSlice);
        RemoveRadialSliceCommand = new RelayCommand(p => RemoveRadialSlice(p as RadialSlice));
        PreviewRadialMenuCommand = new RelayCommand(() => PreviewRadialMenuRequested?.Invoke());

        RefreshDevicesCommand = new RelayCommand(RefreshDevices);
        DetectKeyboardCommand = new RelayCommand(() => BeginDeviceDetect(InputDeviceKind.Keyboard));
        DetectMouseCommand = new RelayCommand(() => BeginDeviceDetect(InputDeviceKind.Mouse));
        DetectHidGamepadCommand = new RelayCommand(() => BeginDeviceDetect(InputDeviceKind.HidGamepad));

        _engine.ActiveStateChanged += OnEngineActiveStateChanged;
        _engine.StateUpdated += OnEngineStateUpdated;
        _engine.QuickSwitchHotkeyTriggered += OnQuickSwitchHotkeyTriggered;
        _engine.RadialMenuOpenRequested += () => DispatchToUi(() => RadialMenuOpenRequested?.Invoke());
        _engine.RadialMenuCloseRequested += () => DispatchToUi(() => RadialMenuCloseRequested?.Invoke());

        PopulateInputSourceOptions();
        RefreshDevices();
        LoadProfiles();
        RefreshDriverStatus();
        RefreshRunningProcesses();
    }

    public RemapProfile SelectedProfile
    {
        get => _currentProfile;
        set
        {
            if (value is not null && !ReferenceEquals(_currentProfile, value))
            {
                if (IsActive)
                    _engine.Stop("Stopped due to profile switch.");

                _currentProfile = value;
                LoadProfileIntoEditor(_currentProfile);
                OnPropertyChanged();
                ProfilesListChanged?.Invoke();
                OverlayConfigChanged?.Invoke();
            }
        }
    }

    public string ProfileName
    {
        get => _currentProfile.Name;
        set
        {
            if (_currentProfile.Name != value)
            {
                _currentProfile.Name = value;
                OnPropertyChanged();
                ProfilesListChanged?.Invoke();
                OverlayConfigChanged?.Invoke();
            }
        }
    }

    public int SelectedQuickSwitchSlot
    {
        get => _currentProfile.QuickSwitchFunctionKey ?? 0;
        set
        {
            int? normalized = value is >= 1 and <= 8 ? value : null;
            if (_currentProfile.QuickSwitchFunctionKey == normalized)
                return;

            if (normalized is int slot)
            {
                foreach (var other in Profiles)
                {
                    if (!ReferenceEquals(other, _currentProfile) && other.QuickSwitchFunctionKey == slot)
                    {
                        other.QuickSwitchFunctionKey = null;
                        if (_persistedProfileNames.ContainsKey(other))
                            _storage.SaveProfile(other);
                    }
                }
            }

            _currentProfile.QuickSwitchFunctionKey = normalized;
            OnPropertyChanged();
            SyncQuickSwitchSlots();
            ProfilesListChanged?.Invoke();
            OverlayConfigChanged?.Invoke();
        }
    }

    public ControllerType SelectedControllerType
    {
        get => _currentProfile.ControllerType;
        set
        {
            if (_currentProfile.ControllerType != value)
            {
                _currentProfile.ControllerType = value;
                RebuildTargetOptions();
                foreach (var row in Mappings)
                    row.SetControllerType(value);

                OnPropertyChanged();
                OnPropertyChanged(nameof(IsPlayStationMode));
                SyncEngineProfile();
                OverlayConfigChanged?.Invoke();
            }
        }
    }

    public bool IsPlayStationMode => SelectedControllerType == ControllerType.DualShock4;

    public bool IsActive
    {
        get => _isActive;
        private set
        {
            if (_isActive != value)
            {
                _isActive = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(ToggleButtonLabel));
                OnPropertyChanged(nameof(MonitorStateLabel));
                OnPropertyChanged(nameof(ActiveHotkeyHeaderLabel));
                OnPropertyChanged(nameof(ActiveHotkeyHeaderValue));
            }
        }
    }

    public bool IsPausedByFocus
    {
        get => _isPausedByFocus;
        private set
        {
            if (_isPausedByFocus != value)
            {
                _isPausedByFocus = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(MonitorStateLabel));
            }
        }
    }

    public bool IsAdsActive { get => _isAdsActive; private set { if (_isAdsActive != value) { _isAdsActive = value; OnPropertyChanged(); } } }
    public bool IsShiftLayerActive { get => _isShiftLayerActive; private set { if (_isShiftLayerActive != value) { _isShiftLayerActive = value; OnPropertyChanged(); } } }

    public string MonitorStateLabel => !IsActive ? "INACTIVE" : (IsPausedByFocus ? "PAUSED" : "ACTIVE");

    public string ToggleButtonLabel => IsActive ? "STOP REMAPPING" : "START REMAPPING";

    public bool IsCapturing { get => _isCapturing; private set { if (_isCapturing != value) { _isCapturing = value; OnPropertyChanged(); OnPropertyChanged(nameof(CapturingDiagramTarget)); OnPropertyChanged(nameof(IsBindingCaptureActive)); } } }
    public GamepadTarget? CapturingDiagramTarget => IsCapturing ? _capturingTargetFromDiagram : null;
    public bool IsBindingCaptureActive => IsCapturing && !_isDeviceDetecting;
    public bool ShouldSwallowWpfKey => IsBindingCaptureActive || (Environment.TickCount64 - _lastCaptureCompletedTickMs < 150);
    public string CaptureBannerText { get => _captureBannerText; private set { _captureBannerText = value; OnPropertyChanged(); } }
    public string StatusMessage { get => _statusMessage; private set { _statusMessage = value; OnPropertyChanged(); } }
    public bool IsDriverInstalled { get => _isDriverInstalled; private set { _isDriverInstalled = value; OnPropertyChanged(); } }
    public string DriverStatusText { get => _driverStatusText; private set { _driverStatusText = value; OnPropertyChanged(); } }

    // Shift Layer
    public ShiftModifierOption SelectedShiftModifier
    {
        get => ShiftModifierOptions.FirstOrDefault(o => Equals(o.Source, _currentProfile.ShiftModifierSource))
               ?? ShiftModifierOptions[0];
        set
        {
            if (!Equals(_currentProfile.ShiftModifierSource, value?.Source))
            {
                _currentProfile.ShiftModifierSource = value?.Source;
                OnPropertyChanged();
                SyncEngineProfile();
            }
        }
    }

    // Mouse Aim Settings
    public MouseAimSettings CurrentMouseAimSettings => _currentProfile.MouseAim;
    public int MouseAimVersion { get => _mouseAimVersion; private set { _mouseAimVersion = value; OnPropertyChanged(); } }

    private void NotifyMouseAimChanged()
    {
        OnPropertyChanged(nameof(CurrentMouseAimSettings));
        MouseAimVersion++;
        SyncEngineProfile();
    }

    public bool MouseAimEnabled
    {
        get => _currentProfile.MouseAim.Enabled;
        set { _currentProfile.MouseAim.Enabled = value; OnPropertyChanged(); NotifyMouseAimChanged(); }
    }

    public StickTarget MouseTargetStick
    {
        get => _currentProfile.MouseAim.TargetStick;
        set { _currentProfile.MouseAim.TargetStick = value; OnPropertyChanged(); NotifyMouseAimChanged(); }
    }

    public double MouseSensitivityX
    {
        get => _currentProfile.MouseAim.SensitivityX;
        set
        {
            _currentProfile.MouseAim.SensitivityX = Math.Round(Math.Clamp(value, 0.2, 4.0), 2);
            OnPropertyChanged();
            NotifyMouseAimChanged();
        }
    }

    public double MouseSensitivityY
    {
        get => _currentProfile.MouseAim.SensitivityY;
        set
        {
            _currentProfile.MouseAim.SensitivityY = Math.Round(Math.Clamp(value, 0.2, 4.0), 2);
            OnPropertyChanged();
            NotifyMouseAimChanged();
        }
    }

    public double MouseAntiDeadzone
    {
        get => _currentProfile.MouseAim.AntiDeadzone;
        set
        {
            _currentProfile.MouseAim.AntiDeadzone = Math.Round(Math.Clamp(value, 0.0, 0.50), 2);
            OnPropertyChanged();
            OnPropertyChanged(nameof(MouseAntiDeadzonePercent));
            OnPropertyChanged(nameof(MouseAntiDeadzonePercentValue));
            NotifyMouseAimChanged();
        }
    }

    public double MouseAntiDeadzonePercentValue
    {
        get => Math.Round(MouseAntiDeadzone * 100.0, 0);
        set => MouseAntiDeadzone = Math.Clamp(value, 0.0, 50.0) / 100.0;
    }

    public string MouseAntiDeadzonePercent => $"{Math.Round(MouseAntiDeadzone * 100)}%";

    public DeadzoneShape MouseDeadzoneShape
    {
        get => _currentProfile.MouseAim.DeadzoneShape;
        set { _currentProfile.MouseAim.DeadzoneShape = value; OnPropertyChanged(); NotifyMouseAimChanged(); }
    }

    public double MouseResponseCurve
    {
        get => _currentProfile.MouseAim.ResponseCurve;
        set
        {
            _currentProfile.MouseAim.ResponseCurve = Math.Round(Math.Clamp(value, 0.5, 2.5), 2);
            OnPropertyChanged();
            NotifyMouseAimChanged();
        }
    }

    public double MouseSmoothing
    {
        get => _currentProfile.MouseAim.Smoothing;
        set
        {
            _currentProfile.MouseAim.Smoothing = Math.Round(Math.Clamp(value, 0.0, 0.80), 2);
            OnPropertyChanged();
            NotifyMouseAimChanged();
        }
    }

    public double MouseMaxDelta
    {
        get => _currentProfile.MouseAim.MaxDeltaForFullDeflection;
        set
        {
            _currentProfile.MouseAim.MaxDeltaForFullDeflection = Math.Round(Math.Clamp(value, 10.0, 120.0), 0);
            OnPropertyChanged();
            NotifyMouseAimChanged();
        }
    }

    public bool MouseInvertY
    {
        get => _currentProfile.MouseAim.InvertY;
        set { _currentProfile.MouseAim.InvertY = value; OnPropertyChanged(); NotifyMouseAimChanged(); }
    }

    public bool AdsSensitivityEnabled
    {
        get => _currentProfile.MouseAim.AdsSensitivityEnabled;
        set { _currentProfile.MouseAim.AdsSensitivityEnabled = value; OnPropertyChanged(); NotifyMouseAimChanged(); }
    }

    public double AdsSensitivityMultiplier
    {
        get => _currentProfile.MouseAim.AdsSensitivityMultiplier;
        set
        {
            _currentProfile.MouseAim.AdsSensitivityMultiplier = Math.Round(Math.Clamp(value, 0.2, 1.5), 2);
            OnPropertyChanged();
            OnPropertyChanged(nameof(AdsMultiplierLabel));
            NotifyMouseAimChanged();
        }
    }

    public string AdsMultiplierLabel => $"{AdsSensitivityMultiplier:F2}x";

    // Keyboard Stick Settings
    public double LeftStickDeflection
    {
        get => _currentProfile.StickKeyboard.LeftStickDeflection;
        set { _currentProfile.StickKeyboard.LeftStickDeflection = Math.Round(value, 2); OnPropertyChanged(); SyncEngineProfile(); }
    }

    public int WalkModifierKey
    {
        get => _currentProfile.StickKeyboard.WalkModifierVirtualKey ?? 0;
        set
        {
            _currentProfile.StickKeyboard.WalkModifierVirtualKey = value == 0 ? null : value;
            OnPropertyChanged();
            SyncEngineProfile();
        }
    }

    public double WalkDeflection
    {
        get => _currentProfile.StickKeyboard.WalkDeflection;
        set { _currentProfile.StickKeyboard.WalkDeflection = Math.Round(value, 2); OnPropertyChanged(); SyncEngineProfile(); }
    }

    // Hotkey & Failsafe Settings
    public bool HotkeyRequireCtrl
    {
        get => _currentProfile.ToggleHotkey.RequireCtrl;
        set { _currentProfile.ToggleHotkey.RequireCtrl = value; OnPropertyChanged(); OnPropertyChanged(nameof(HotkeyDisplayName)); OnPropertyChanged(nameof(ActiveHotkeyHeaderValue)); SyncEngineProfile(); }
    }

    public bool HotkeyRequireAlt
    {
        get => _currentProfile.ToggleHotkey.RequireAlt;
        set { _currentProfile.ToggleHotkey.RequireAlt = value; OnPropertyChanged(); OnPropertyChanged(nameof(HotkeyDisplayName)); OnPropertyChanged(nameof(ActiveHotkeyHeaderValue)); SyncEngineProfile(); }
    }

    public bool HotkeyRequireShift
    {
        get => _currentProfile.ToggleHotkey.RequireShift;
        set { _currentProfile.ToggleHotkey.RequireShift = value; OnPropertyChanged(); OnPropertyChanged(nameof(HotkeyDisplayName)); OnPropertyChanged(nameof(ActiveHotkeyHeaderValue)); SyncEngineProfile(); }
    }

    public int HotkeyVirtualKeyCode
    {
        get => _currentProfile.ToggleHotkey.VirtualKeyCode;
        set { _currentProfile.ToggleHotkey.VirtualKeyCode = value; OnPropertyChanged(); OnPropertyChanged(nameof(HotkeyDisplayName)); OnPropertyChanged(nameof(ActiveHotkeyHeaderValue)); SyncEngineProfile(); }
    }

    public bool StartHotkeyEnabled
    {
        get => _currentProfile.StartHotkey.Enabled;
        set { _currentProfile.StartHotkey.Enabled = value; OnPropertyChanged(); OnPropertyChanged(nameof(StartHotkeyDisplayName)); OnPropertyChanged(nameof(ActiveHotkeyHeaderValue)); SyncEngineProfile(); }
    }

    public bool StartHotkeyRequireCtrl
    {
        get => _currentProfile.StartHotkey.RequireCtrl;
        set { _currentProfile.StartHotkey.RequireCtrl = value; OnPropertyChanged(); OnPropertyChanged(nameof(StartHotkeyDisplayName)); OnPropertyChanged(nameof(ActiveHotkeyHeaderValue)); SyncEngineProfile(); }
    }

    public bool StartHotkeyRequireAlt
    {
        get => _currentProfile.StartHotkey.RequireAlt;
        set { _currentProfile.StartHotkey.RequireAlt = value; OnPropertyChanged(); OnPropertyChanged(nameof(StartHotkeyDisplayName)); OnPropertyChanged(nameof(ActiveHotkeyHeaderValue)); SyncEngineProfile(); }
    }

    public bool StartHotkeyRequireShift
    {
        get => _currentProfile.StartHotkey.RequireShift;
        set { _currentProfile.StartHotkey.RequireShift = value; OnPropertyChanged(); OnPropertyChanged(nameof(StartHotkeyDisplayName)); OnPropertyChanged(nameof(ActiveHotkeyHeaderValue)); SyncEngineProfile(); }
    }

    public int StartHotkeyVirtualKeyCode
    {
        get => _currentProfile.StartHotkey.VirtualKeyCode;
        set { _currentProfile.StartHotkey.VirtualKeyCode = value; OnPropertyChanged(); OnPropertyChanged(nameof(StartHotkeyDisplayName)); OnPropertyChanged(nameof(ActiveHotkeyHeaderValue)); SyncEngineProfile(); }
    }

    public bool AutoDisableOnDesktopSwitch
    {
        get => _currentProfile.ToggleHotkey.AutoDisableOnDesktopSwitch;
        set { _currentProfile.ToggleHotkey.AutoDisableOnDesktopSwitch = value; OnPropertyChanged(); SyncEngineProfile(); }
    }

    public bool AllowAltTab
    {
        get => _currentProfile.ToggleHotkey.AllowAltTab;
        set { _currentProfile.ToggleHotkey.AllowAltTab = value; OnPropertyChanged(); SyncEngineProfile(); }
    }

    public string HotkeyDisplayName => _currentProfile.ToggleHotkey.DisplayName;
    public string StartHotkeyDisplayName => _currentProfile.StartHotkey.DisplayName;
    public string ActiveHotkeyHeaderLabel => IsActive ? "STOP HOTKEY" : "START HOTKEY";
    public string ActiveHotkeyHeaderValue => IsActive ? HotkeyDisplayName : StartHotkeyDisplayName;

    // Auto-Pause Window Focus Settings
    public bool AutoPauseWhenUnfocused
    {
        get => _currentProfile.FocusSettings.AutoPauseWhenUnfocused;
        set { _currentProfile.FocusSettings.AutoPauseWhenUnfocused = value; OnPropertyChanged(); SyncEngineProfile(); }
    }

    public string TargetProcessNames
    {
        get => _currentProfile.FocusSettings.TargetProcessNames;
        set { _currentProfile.FocusSettings.TargetProcessNames = value; OnPropertyChanged(); SyncEngineProfile(); }
    }

    public string? SelectedRunningProcess
    {
        get => _selectedRunningProcess;
        set { _selectedRunningProcess = value; OnPropertyChanged(); }
    }

    // Tray & HUD Overlay Settings
    public bool ShowHudOverlay
    {
        get => _currentProfile.Overlay.ShowHudOverlay;
        set { _currentProfile.Overlay.ShowHudOverlay = value; OnPropertyChanged(); OverlayConfigChanged?.Invoke(); }
    }

    public bool MinimizeToTray
    {
        get => _currentProfile.Overlay.MinimizeToTray;
        set { _currentProfile.Overlay.MinimizeToTray = value; OnPropertyChanged(); }
    }

    public bool IsAdvancedMode
    {
        get => _currentProfile.Overlay.AdvancedUiMode;
        set
        {
            if (_currentProfile.Overlay.AdvancedUiMode != value)
            {
                _currentProfile.Overlay.AdvancedUiMode = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(UiModeLabel));
            }
        }
    }

    public string UiModeLabel => IsAdvancedMode ? "Advanced" : "Basic";

    public RemapDirection SelectedDirection
    {
        get => _currentProfile.Direction;
        set
        {
            if (_currentProfile.Direction != value)
            {
                if (IsActive)
                    _engine.Stop("Stopped due to mode switch.");
                _currentProfile.Direction = value;
                OnPropertyChanged();
                SyncEngineProfile();
            }
        }
    }

    public int LeftStickRampUpMs
    {
        get => _currentProfile.StickKeyboard.RampUpMs;
        set { _currentProfile.StickKeyboard.RampUpMs = Math.Clamp(value, 0, 300); OnPropertyChanged(); SyncEngineProfile(); }
    }

    // Combos & Chords
    public ComboEntry? SelectedCombo
    {
        get => _selectedCombo;
        set
        {
            _selectedCombo = value;
            SelectedComboSteps.Clear();
            if (value is not null)
            {
                foreach (var step in value.Steps)
                    SelectedComboSteps.Add(step);
            }
            OnPropertyChanged();
        }
    }

    // Physical Pad -> KBM Settings
    public bool StickToMouseEnabled
    {
        get => _currentProfile.PadToKbm.StickToMouseEnabled;
        set { _currentProfile.PadToKbm.StickToMouseEnabled = value; OnPropertyChanged(); SyncEngineProfile(); }
    }

    public StickTarget PadMouseStick
    {
        get => _currentProfile.PadToKbm.MouseStick;
        set { _currentProfile.PadToKbm.MouseStick = value; OnPropertyChanged(); SyncEngineProfile(); }
    }

    public double PadMouseSpeed
    {
        get => _currentProfile.PadToKbm.MouseSpeed;
        set { _currentProfile.PadToKbm.MouseSpeed = Math.Round(value, 1); OnPropertyChanged(); SyncEngineProfile(); }
    }

    public double PadStickDeadzone
    {
        get => _currentProfile.PadToKbm.StickDeadzone;
        set { _currentProfile.PadToKbm.StickDeadzone = Math.Round(value, 2); OnPropertyChanged(); SyncEngineProfile(); }
    }

    public bool LeftStickToWasd
    {
        get => _currentProfile.PadToKbm.LeftStickToWasd;
        set { _currentProfile.PadToKbm.LeftStickToWasd = value; OnPropertyChanged(); SyncEngineProfile(); }
    }

    // Physical Pad -> Virtual Pad Settings
    public bool ForwardRumble
    {
        get => _currentProfile.PadToPad.ForwardRumble;
        set { _currentProfile.PadToPad.ForwardRumble = value; OnPropertyChanged(); SyncEngineProfile(); }
    }

    public double PadToPadDeadzone
    {
        get => _currentProfile.PadToPad.StickDeadzone;
        set { _currentProfile.PadToPad.StickDeadzone = Math.Round(value, 2); OnPropertyChanged(); SyncEngineProfile(); }
    }

    public double PadToPadCurve
    {
        get => _currentProfile.PadToPad.StickCurve;
        set { _currentProfile.PadToPad.StickCurve = Math.Round(value, 2); OnPropertyChanged(); SyncEngineProfile(); }
    }

    // Gyro Settings
    public bool GyroEnabled
    {
        get => _currentProfile.Gyro.Enabled;
        set { _currentProfile.Gyro.Enabled = value; OnPropertyChanged(); SyncEngineProfile(); }
    }

    public GyroActivationMode GyroActivation
    {
        get => _currentProfile.Gyro.Activation;
        set { _currentProfile.Gyro.Activation = value; OnPropertyChanged(); SyncEngineProfile(); }
    }

    public GyroOutputMode GyroOutput
    {
        get => _currentProfile.Gyro.Output;
        set { _currentProfile.Gyro.Output = value; OnPropertyChanged(); SyncEngineProfile(); }
    }

    public double GyroSensitivityX
    {
        get => _currentProfile.Gyro.SensitivityX;
        set { _currentProfile.Gyro.SensitivityX = Math.Round(value, 2); OnPropertyChanged(); SyncEngineProfile(); }
    }

    public double GyroSensitivityY
    {
        get => _currentProfile.Gyro.SensitivityY;
        set { _currentProfile.Gyro.SensitivityY = Math.Round(value, 2); OnPropertyChanged(); SyncEngineProfile(); }
    }

    public double GyroDeadzone
    {
        get => _currentProfile.Gyro.Deadzone;
        set { _currentProfile.Gyro.Deadzone = Math.Round(value, 3); OnPropertyChanged(); SyncEngineProfile(); }
    }

    public bool GyroInvertX
    {
        get => _currentProfile.Gyro.InvertX;
        set { _currentProfile.Gyro.InvertX = value; OnPropertyChanged(); SyncEngineProfile(); }
    }

    public bool GyroInvertY
    {
        get => _currentProfile.Gyro.InvertY;
        set { _currentProfile.Gyro.InvertY = value; OnPropertyChanged(); SyncEngineProfile(); }
    }

    // Radial Menu Settings
    public bool RadialMenuEnabled
    {
        get => _currentProfile.RadialMenu.Enabled;
        set { _currentProfile.RadialMenu.Enabled = value; OnPropertyChanged(); SyncEngineProfile(); }
    }

    public InputSource RadialTriggerSource
    {
        get => _currentProfile.RadialMenu.Trigger;
        set { _currentProfile.RadialMenu.Trigger = value; OnPropertyChanged(); SyncEngineProfile(); }
    }

    // Multi-Device Selection
    public string? SelectedKeyboardId
    {
        get => _currentProfile.Devices.SelectedKeyboardId;
        set { _currentProfile.Devices.SelectedKeyboardId = value; OnPropertyChanged(); SyncEngineProfile(); }
    }

    public string? SelectedMouseId
    {
        get => _currentProfile.Devices.SelectedMouseId;
        set { _currentProfile.Devices.SelectedMouseId = value; OnPropertyChanged(); SyncEngineProfile(); }
    }

    public int SelectedXInputSlot
    {
        get => _currentProfile.Devices.SelectedXInputSlot;
        set { _currentProfile.Devices.SelectedXInputSlot = value; OnPropertyChanged(); SyncEngineProfile(); }
    }

    public string? SelectedHidGamepadId
    {
        get => _currentProfile.Devices.SelectedHidGamepadId;
        set { _currentProfile.Devices.SelectedHidGamepadId = value; OnPropertyChanged(); SyncEngineProfile(); }
    }

    public void TriggerRadialSlice(RadialSlice slice) => _engine.TriggerRadialSlice(slice);

    // Live Visualizer Properties
    public double LeftStickX { get => _leftStickX; private set { _leftStickX = value; OnPropertyChanged(); } }
    public double LeftStickY { get => _leftStickY; private set { _leftStickY = value; OnPropertyChanged(); } }
    public double RightStickX { get => _rightStickX; private set { _rightStickX = value; OnPropertyChanged(); } }
    public double RightStickY { get => _rightStickY; private set { _rightStickY = value; OnPropertyChanged(); } }
    public byte LeftTrigger { get => _leftTrigger; private set { _leftTrigger = value; OnPropertyChanged(); } }
    public byte RightTrigger { get => _rightTrigger; private set { _rightTrigger = value; OnPropertyChanged(); } }
    public string ActiveButtonsSummary { get => _activeButtonsSummary; private set { _activeButtonsSummary = value; OnPropertyChanged(); } }
    public IReadOnlyCollection<GamepadTarget> ActiveTargets { get => _activeTargets; private set { _activeTargets = value; OnPropertyChanged(); } }

    public void ProcessRawInputMessage(IntPtr lParam) => _engine.ProcessRawInputMessage(lParam);

    public void ToggleRemapping()
    {
        if (IsActive)
        {
            _engine.Stop("Stopped by user.");
            return;
        }

        SyncEngineProfile();
        if (!_engine.Start(out string msg))
        {
            StatusMessage = msg;
            AddLog(msg);
            RefreshDriverStatus();
        }
    }

    public void BindTargetFromDiagram(GamepadTarget target)
    {
        _isAddingNewMapping = false;
        _isDeviceDetecting = false;
        _capturingRow = null;
        _capturingTargetFromDiagram = target;
        IsCapturing = true;
        OnPropertyChanged(nameof(CapturingDiagramTarget));
        OnPropertyChanged(nameof(IsBindingCaptureActive));
        string label = GamepadTargetLabels.GetLabel(target, SelectedControllerType);
        CaptureBannerText = $"Listening for [{label}] — press any keyboard key, mouse button, or scroll wheel (click Cancel to abort)...";
        _engine.StartCapture(OnInputCaptured);
    }

    public bool TryCompleteCaptureFromWpfKey(int virtualKeyCode)
    {
        if (!IsBindingCaptureActive || virtualKeyCode <= 0)
            return false;

        return _engine.TryCompleteCapture(InputSource.FromKey(virtualKeyCode));
    }

    public void SetCaptureExcludeRect(int left, int top, int right, int bottom) =>
        _engine.SetCaptureExcludeRect(left, top, right, bottom);

    public void ClearCaptureExcludeRect() => _engine.ClearCaptureExcludeRect();

    private void LoadProfiles()
    {
        Profiles.Clear();
        _persistedProfileNames.Clear();
        foreach (var profile in _storage.LoadAllProfiles())
        {
            Profiles.Add(profile);
            _persistedProfileNames[profile] = profile.Name;
        }

        _currentProfile = Profiles[0];
        LoadProfileIntoEditor(_currentProfile);
        SyncQuickSwitchSlots();
        OnPropertyChanged(nameof(SelectedProfile));
        ProfilesListChanged?.Invoke();
    }

    private void LoadProfileIntoEditor(RemapProfile profile)
    {
        RebuildTargetOptions();
        ClearMappingRows();
        foreach (var entry in profile.Mappings)
            AddMappingRow(entry, profile.ControllerType);

        Combos.Clear();
        foreach (var combo in profile.Combos)
            Combos.Add(combo);
        SelectedCombo = Combos.FirstOrDefault();

        PadToKbmBindings.Clear();
        if (profile.PadToKbm.Bindings.Count == 0)
            profile.PadToKbm.Bindings = GamepadToKbmSettings.CreateDefaultBindings();
        foreach (var b in profile.PadToKbm.Bindings)
        {
            EnsureInputSourceOption(b.Output);
            PadToKbmBindings.Add(b);
        }

        PadToPadOverrides.Clear();
        foreach (var ov in profile.PadToPad.ButtonOverrides)
            PadToPadOverrides.Add(ov);

        RadialSlices.Clear();
        if (profile.RadialMenu.Slices.Count == 0)
            profile.RadialMenu.Slices = RadialMenuSettings.CreateDefaultSlices();
        foreach (var slice in profile.RadialMenu.Slices)
            RadialSlices.Add(slice);

        EnsureInputSourceOption(profile.RadialMenu.Trigger);
        EnsureSavedDevicesInLists(profile.Devices);

        OnPropertyChanged(string.Empty);
        MouseAimVersion++;
        SyncEngineProfile();
    }

    private void RebuildTargetOptions()
    {
        TargetOptions.Clear();
        foreach (GamepadTarget target in Enum.GetValues<GamepadTarget>())
            TargetOptions.Add(new TargetOption(target, SelectedControllerType));
    }

    private void PopulateInputSourceOptions()
    {
        InputSourceOptions.Clear();

        foreach (MouseButtonKind mouse in new[]
                 {
                     MouseButtonKind.Left,
                     MouseButtonKind.Right,
                     MouseButtonKind.Middle,
                     MouseButtonKind.XButton1,
                     MouseButtonKind.XButton2,
                     MouseButtonKind.WheelUp,
                     MouseButtonKind.WheelDown
                 })
        {
            InputSourceOptions.Add(InputSource.FromMouse(mouse));
        }

        for (int vk = 0x41; vk <= 0x5A; vk++) // A-Z
            InputSourceOptions.Add(InputSource.FromKey(vk));

        for (int vk = 0x30; vk <= 0x39; vk++) // 0-9
            InputSourceOptions.Add(InputSource.FromKey(vk));

        foreach (int vk in new[]
                 {
                     0x20, 0x09, 0x1B, 0x0D, 0x08, // Space, Tab, Escape, Enter, Backspace
                     0xA0, 0xA1, 0xA2, 0xA3, 0xA4, 0xA5, 0x14, // L/R Shift, Ctrl, Alt, CapsLock
                     0x5B, 0x5C, 0x5D, 0x13, 0x2C, 0x90, 0x91, // LWin, RWin, Apps, Pause, PrintScreen, NumLock, ScrollLock
                     0x26, 0x28, 0x25, 0x27, // Arrows
                     0x2D, 0x2E, 0x24, 0x23, 0x21, 0x22, // Insert, Delete, Home, End, PageUp, PageDown
                     0xC0, 0xBD, 0xBB, 0xDB, 0xDD, 0xDC, 0xBA, 0xDE, 0xBC, 0xBE, 0xBF // Punctuation
                 })
        {
            InputSourceOptions.Add(InputSource.FromKey(vk));
        }

        for (int vk = 0x60; vk <= 0x69; vk++) // Numpad 0-9
            InputSourceOptions.Add(InputSource.FromKey(vk));

        foreach (int vk in new[] { 0x6A, 0x6B, 0x6D, 0x6E, 0x6F }) // Numpad * + - . /
            InputSourceOptions.Add(InputSource.FromKey(vk));

        for (int vk = 0x70; vk <= 0x7B; vk++) // F1-F12
            InputSourceOptions.Add(InputSource.FromKey(vk));
    }

    private void EnsureInputSourceOption(InputSource source)
    {
        if (!InputSourceOptions.Contains(source))
            InputSourceOptions.Add(source);
    }

    private void AddMappingRow(MappingEntry entry, ControllerType controllerType)
    {
        EnsureInputSourceOption(entry.Source);
        var row = new MappingRowViewModel(entry, controllerType);
        row.PropertyChanged += OnMappingRowPropertyChanged;
        Mappings.Add(row);
    }

    private void ClearMappingRows()
    {
        foreach (var row in Mappings)
            row.PropertyChanged -= OnMappingRowPropertyChanged;
        Mappings.Clear();
    }

    private void OnMappingRowPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(MappingRowViewModel.Source)
            or nameof(MappingRowViewModel.Target)
            or nameof(MappingRowViewModel.SuppressOriginal)
            or nameof(MappingRowViewModel.Mode)
            or nameof(MappingRowViewModel.TurboRateHz)
            or nameof(MappingRowViewModel.ShiftLayerOnly)
            or nameof(MappingRowViewModel.Activator)
            or nameof(MappingRowViewModel.TriggerDepth))
        {
            SyncEngineProfile();
        }
    }

    private void SyncEngineProfile()
    {
        _currentProfile.Mappings = Mappings.Select(m => m.ToModel()).ToList();
        _currentProfile.Combos = Combos.ToList();
        if (_selectedCombo is not null)
            _selectedCombo.Steps = SelectedComboSteps.ToList();
        _currentProfile.PadToKbm.Bindings = PadToKbmBindings.ToList();
        _currentProfile.PadToPad.ButtonOverrides = PadToPadOverrides.ToList();
        _currentProfile.RadialMenu.Slices = RadialSlices.ToList();
        _engine.SetProfile(_currentProfile);
        BindingsChanged?.Invoke();
    }

    private void AddCombo()
    {
        var combo = new ComboEntry
        {
            Name = $"Combo {Combos.Count + 1}",
            Trigger = InputSource.FromKey(0x46),
            SimultaneousChord = false,
            Steps = [new ComboStep(GamepadTarget.A, 60, 40)]
        };
        Combos.Add(combo);
        SelectedCombo = combo;
        SyncEngineProfile();
    }

    private void RemoveCombo(ComboEntry? combo)
    {
        if (combo is null) return;
        Combos.Remove(combo);
        SelectedCombo = Combos.FirstOrDefault();
        SyncEngineProfile();
    }

    private void AddChordPreset()
    {
        var chord = new ComboEntry
        {
            Name = "Ultimate Chord (F → LB + RB)",
            Trigger = InputSource.FromKey(0x46), // F
            SimultaneousChord = true,
            Steps =
            [
                new ComboStep(GamepadTarget.LeftBumper, 60, 0),
                new ComboStep(GamepadTarget.RightBumper, 60, 0)
            ]
        };
        Combos.Add(chord);
        SelectedCombo = chord;
        SyncEngineProfile();
        AddLog("Added chord preset: F → LB + RB simultaneously.");
    }

    private void AddComboPreset()
    {
        var macro = new ComboEntry
        {
            Name = "Reload + Swap Macro (X → Y)",
            Trigger = InputSource.FromKey(0x54), // T
            SimultaneousChord = false,
            Steps =
            [
                new ComboStep(GamepadTarget.X, 70, 60),
                new ComboStep(GamepadTarget.Y, 70, 0)
            ]
        };
        Combos.Add(macro);
        SelectedCombo = macro;
        SyncEngineProfile();
        AddLog("Added macro preset: T → X then Y.");
    }

    private void AddComboStep()
    {
        if (SelectedCombo is null) return;
        var step = new ComboStep(GamepadTarget.A, 60, 40);
        SelectedComboSteps.Add(step);
        SyncEngineProfile();
    }

    private void RemoveComboStep(ComboStep? step)
    {
        if (SelectedCombo is null || step is null) return;
        SelectedComboSteps.Remove(step);
        SyncEngineProfile();
    }

    private void AddPadToKbmBinding()
    {
        PadToKbmBindings.Add(new GamepadToKbmEntry(GamepadTarget.A, InputSource.FromKey(0x20)));
        SyncEngineProfile();
    }

    private void RemovePadToKbmBinding(GamepadToKbmEntry? entry)
    {
        if (entry is null) return;
        PadToKbmBindings.Remove(entry);
        SyncEngineProfile();
    }

    private void AddPadOverride()
    {
        PadToPadOverrides.Add(new PadToPadOverride(GamepadTarget.A, GamepadTarget.B));
        SyncEngineProfile();
    }

    private void RemovePadOverride(PadToPadOverride? ov)
    {
        if (ov is null) return;
        PadToPadOverrides.Remove(ov);
        SyncEngineProfile();
    }

    private void AddRadialSlice()
    {
        RadialSlices.Add(new RadialSlice($"Action {RadialSlices.Count + 1}", GamepadTarget.A));
        SyncEngineProfile();
    }

    private void RemoveRadialSlice(RadialSlice? slice)
    {
        if (slice is null) return;
        RadialSlices.Remove(slice);
        SyncEngineProfile();
    }

    private void BeginAddMapping()
    {
        _isAddingNewMapping = true;
        _isDeviceDetecting = false;
        _capturingRow = null;
        _capturingTargetFromDiagram = null;
        IsCapturing = true;
        OnPropertyChanged(nameof(CapturingDiagramTarget));
        OnPropertyChanged(nameof(IsBindingCaptureActive));
        CaptureBannerText = "Listening — press any keyboard key, mouse button, or scroll wheel to add a mapping (click Cancel to abort)...";
        _engine.StartCapture(OnInputCaptured);
    }

    private void BeginRebind(MappingRowViewModel? row)
    {
        if (row is null) return;
        _isAddingNewMapping = false;
        _isDeviceDetecting = false;
        _capturingTargetFromDiagram = null;
        _capturingRow = row;
        IsCapturing = true;
        OnPropertyChanged(nameof(CapturingDiagramTarget));
        OnPropertyChanged(nameof(IsBindingCaptureActive));
        CaptureBannerText = $"Listening for [{row.TargetDisplayName}] — press any keyboard key, mouse button, or scroll wheel (click Cancel to abort)...";
        _engine.StartCapture(OnInputCaptured);
    }

    private void OnInputCaptured(InputSource source)
    {
        DispatchToUi(() =>
        {
            _lastCaptureCompletedTickMs = Environment.TickCount64;
            _isDeviceDetecting = false;
            IsCapturing = false;
            CaptureBannerText = string.Empty;

            if (_capturingTargetFromDiagram is GamepadTarget diagramTarget)
            {
                var existing = Mappings.FirstOrDefault(m => m.Target == diagramTarget && !m.ShiftLayerOnly);
                if (existing is not null)
                {
                    EnsureInputSourceOption(source);
                    existing.Source = source;
                }
                else
                {
                    AddMappingRow(new MappingEntry(source, diagramTarget, true), SelectedControllerType);
                }

                string label = GamepadTargetLabels.GetLabel(diagramTarget, SelectedControllerType);
                AddLog($"Bound [{label}] to {source.DisplayName}");
            }
            else if (_isAddingNewMapping)
            {
                var entry = new MappingEntry(source, GamepadTarget.A, true);
                AddMappingRow(entry, SelectedControllerType);
                AddLog($"Added mapping: {source.DisplayName} -> {GamepadTargetLabels.GetLabel(GamepadTarget.A, SelectedControllerType)}");
            }
            else if (_capturingRow is not null)
            {
                EnsureInputSourceOption(source);
                _capturingRow.Source = source;
                AddLog($"Rebound [{_capturingRow.TargetDisplayName}] to {source.DisplayName}");
            }

            _capturingRow = null;
            _capturingTargetFromDiagram = null;
            _isAddingNewMapping = false;
            OnPropertyChanged(nameof(CapturingDiagramTarget));
            OnPropertyChanged(nameof(IsBindingCaptureActive));
            SyncEngineProfile();
        });
    }

    private void CancelCapture()
    {
        _engine.CancelCapture();
        _engine.CancelDeviceDetect();
        _isDeviceDetecting = false;
        _capturingRow = null;
        _capturingTargetFromDiagram = null;
        _isAddingNewMapping = false;
        IsCapturing = false;
        CaptureBannerText = string.Empty;
        OnPropertyChanged(nameof(CapturingDiagramTarget));
        OnPropertyChanged(nameof(IsBindingCaptureActive));
    }

    private void RefreshDevices()
    {
        Keyboards.Clear();
        foreach (var kb in DeviceDiscoveryService.GetKeyboards())
            Keyboards.Add(kb);

        Mice.Clear();
        foreach (var mouse in DeviceDiscoveryService.GetMice())
            Mice.Add(mouse);

        HidGamepads.Clear();
        foreach (var pad in DeviceDiscoveryService.GetHidGamepads())
            HidGamepads.Add(pad);

        XInputSlots.Clear();
        foreach (var slot in DeviceDiscoveryService.GetXInputSlots())
            XInputSlots.Add(slot);

        EnsureSavedDevicesInLists(_currentProfile.Devices);
        OnPropertyChanged(nameof(SelectedKeyboardId));
        OnPropertyChanged(nameof(SelectedMouseId));
        OnPropertyChanged(nameof(SelectedXInputSlot));
        OnPropertyChanged(nameof(SelectedHidGamepadId));
    }

    private void EnsureSavedDevicesInLists(DeviceSelectionSettings devices)
    {
        EnsureDeviceInCollection(Keyboards, devices.SelectedKeyboardId, InputDeviceKind.Keyboard);
        EnsureDeviceInCollection(Mice, devices.SelectedMouseId, InputDeviceKind.Mouse);
        EnsureDeviceInCollection(HidGamepads, devices.SelectedHidGamepadId, InputDeviceKind.HidGamepad);
    }

    private static void EnsureDeviceInCollection(
        ObservableCollection<InputDeviceInfo> collection,
        string? deviceId,
        InputDeviceKind kind)
    {
        if (string.IsNullOrWhiteSpace(deviceId))
            return;

        if (!collection.Any(d => string.Equals(d.DeviceId, deviceId, StringComparison.OrdinalIgnoreCase)))
        {
            string name = DeviceDiscoveryService.BuildFriendlyName(deviceId, kind, collection.Count);
            collection.Add(new InputDeviceInfo(deviceId, name, kind, IntPtr.Zero));
        }
    }

    private void BeginDeviceDetect(InputDeviceKind kind)
    {
        _isAddingNewMapping = false;
        _isDeviceDetecting = true;
        _capturingRow = null;
        _capturingTargetFromDiagram = null;
        IsCapturing = true;
        OnPropertyChanged(nameof(CapturingDiagramTarget));
        OnPropertyChanged(nameof(IsBindingCaptureActive));
        CaptureBannerText = kind switch
        {
            InputDeviceKind.Keyboard => "Press any key on the physical Keyboard you want to use...",
            InputDeviceKind.Mouse => "Move or click the physical Mouse you want to use...",
            _ => "Move sticks or press any button on the DualSense/DualShock HID controller..."
        };

        _engine.StartDeviceDetect(kind, detectedId =>
        {
            DispatchToUi(() =>
            {
                _isDeviceDetecting = false;
                IsCapturing = false;
                CaptureBannerText = string.Empty;
                OnPropertyChanged(nameof(CapturingDiagramTarget));
                OnPropertyChanged(nameof(IsBindingCaptureActive));

                switch (kind)
                {
                    case InputDeviceKind.Keyboard:
                        EnsureDeviceInCollection(Keyboards, detectedId, InputDeviceKind.Keyboard);
                        SelectedKeyboardId = detectedId;
                        AddLog($"Selected keyboard: {Keyboards.FirstOrDefault(d => string.Equals(d.DeviceId, detectedId, StringComparison.OrdinalIgnoreCase))?.DisplayName ?? detectedId}");
                        break;
                    case InputDeviceKind.Mouse:
                        EnsureDeviceInCollection(Mice, detectedId, InputDeviceKind.Mouse);
                        SelectedMouseId = detectedId;
                        AddLog($"Selected mouse: {Mice.FirstOrDefault(d => string.Equals(d.DeviceId, detectedId, StringComparison.OrdinalIgnoreCase))?.DisplayName ?? detectedId}");
                        break;
                    case InputDeviceKind.HidGamepad:
                        EnsureDeviceInCollection(HidGamepads, detectedId, InputDeviceKind.HidGamepad);
                        SelectedHidGamepadId = detectedId;
                        AddLog($"Selected HID controller: {HidGamepads.FirstOrDefault(d => string.Equals(d.DeviceId, detectedId, StringComparison.OrdinalIgnoreCase))?.DisplayName ?? detectedId}");
                        break;
                }
            });
        });
    }

    private void RemoveMapping(MappingRowViewModel? row)
    {
        if (row is null) return;
        row.PropertyChanged -= OnMappingRowPropertyChanged;
        Mappings.Remove(row);
        SyncEngineProfile();
    }

    private void ResetToFpsDefaults()
    {
        var defaults = RemapProfile.CreateDefaultFpsProfile();
        _currentProfile.Mappings = defaults.Mappings;
        _currentProfile.MouseAim = defaults.MouseAim;
        _currentProfile.StickKeyboard = defaults.StickKeyboard;
        _currentProfile.ShiftModifierSource = defaults.ShiftModifierSource;
        LoadProfileIntoEditor(_currentProfile);
        AddLog("Reset mappings and mouse aim to FPS defaults.");
    }

    private void SaveCurrentProfile()
    {
        SyncEngineProfile();

        if (_persistedProfileNames.TryGetValue(_currentProfile, out string? oldName) &&
            !string.Equals(oldName, _currentProfile.Name, StringComparison.OrdinalIgnoreCase) &&
            !Profiles.Any(p => !ReferenceEquals(p, _currentProfile) && string.Equals(p.Name, oldName, StringComparison.OrdinalIgnoreCase)))
        {
            _storage.DeleteProfile(oldName);
        }

        _storage.SaveProfile(_currentProfile);
        _persistedProfileNames[_currentProfile] = _currentProfile.Name;
        SyncQuickSwitchSlots();
        StatusMessage = $"Saved profile '{_currentProfile.Name}'.";
        AddLog(StatusMessage);
        ProfilesListChanged?.Invoke();
    }

    private void CreateNewProfile()
    {
        string baseName = "Custom Profile";
        int index = 1;
        while (Profiles.Any(p => string.Equals(p.Name, $"{baseName} {index}", StringComparison.OrdinalIgnoreCase)))
            index++;

        var newProfile = RemapProfile.CreateDefaultFpsProfile();
        newProfile.Name = $"{baseName} {index}";
        newProfile.ControllerType = SelectedControllerType;
        _storage.SaveProfile(newProfile);
        _persistedProfileNames[newProfile] = newProfile.Name;
        Profiles.Add(newProfile);
        SelectedProfile = newProfile;
        SyncQuickSwitchSlots();
        AddLog($"Created profile '{newProfile.Name}'.");
    }

    private void DuplicateCurrentProfile()
    {
        SyncEngineProfile();
        string sourceName = _currentProfile.Name;

        string json = ProfileStorageService.SerializeProfile(_currentProfile);
        var clone = ProfileStorageService.DeserializeProfile(json) ?? RemapProfile.CreateDefaultFpsProfile();

        string copyBase = $"{sourceName} (Copy)";
        string candidate = copyBase;
        int copyIndex = 2;
        while (Profiles.Any(p => string.Equals(p.Name, candidate, StringComparison.OrdinalIgnoreCase)))
        {
            candidate = $"{sourceName} (Copy {copyIndex})";
            copyIndex++;
        }

        clone.Name = candidate;
        clone.QuickSwitchFunctionKey = null;

        _storage.SaveProfile(clone);
        _persistedProfileNames[clone] = clone.Name;
        Profiles.Add(clone);
        SelectedProfile = clone;
        SyncQuickSwitchSlots();
        StatusMessage = $"Copied profile '{sourceName}' -> '{clone.Name}'.";
        AddLog(StatusMessage);
    }

    public void DeleteCurrentProfile()
    {
        if (IsActive)
            _engine.Stop("Stopped due to profile deletion.");

        var toRemove = _currentProfile;
        string deletedName = toRemove.Name;

        if (_persistedProfileNames.TryGetValue(toRemove, out string? savedName))
        {
            if (!Profiles.Any(p => !ReferenceEquals(p, toRemove) && string.Equals(p.Name, savedName, StringComparison.OrdinalIgnoreCase)))
                _storage.DeleteProfile(savedName);
            _persistedProfileNames.Remove(toRemove);
        }

        if (!Profiles.Any(p => !ReferenceEquals(p, toRemove) && string.Equals(p.Name, deletedName, StringComparison.OrdinalIgnoreCase)))
            _storage.DeleteProfile(deletedName);

        Profiles.Remove(toRemove);

        if (Profiles.Count == 0)
        {
            var fallback = RemapProfile.CreateDefaultFpsProfile();
            _storage.SaveProfile(fallback);
            _persistedProfileNames[fallback] = fallback.Name;
            Profiles.Add(fallback);
        }

        _currentProfile = Profiles[0];
        LoadProfileIntoEditor(_currentProfile);
        SyncQuickSwitchSlots();
        OnPropertyChanged(nameof(SelectedProfile));
        ProfilesListChanged?.Invoke();
        OverlayConfigChanged?.Invoke();

        StatusMessage = $"Deleted profile '{deletedName}'.";
        AddLog(StatusMessage);
    }

    private void ImportProfile()
    {
        var dialog = new OpenFileDialog
        {
            Filter = "JSON Profiles (*.json)|*.json|All Files (*.*)|*.*",
            Title = "Import Remap Profile"
        };

        if (dialog.ShowDialog() == true)
        {
            try
            {
                var imported = _storage.ImportProfile(dialog.FileName);
                _storage.SaveProfile(imported);
                _persistedProfileNames[imported] = imported.Name;
                Profiles.Add(imported);
                SelectedProfile = imported;
                SyncQuickSwitchSlots();
                AddLog($"Imported profile '{imported.Name}'.");
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Could not import profile: {ex.Message}", "Import Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }
    }

    private void SyncQuickSwitchSlots()
    {
        _engine.SetQuickSwitchSlots(Profiles
            .Where(p => p.QuickSwitchFunctionKey is >= 1 and <= 8)
            .Select(p => p.QuickSwitchFunctionKey!.Value));
    }

    public bool SwitchProfileByFunctionKey(int slot)
    {
        var target = Profiles.FirstOrDefault(p => p.QuickSwitchFunctionKey == slot);
        if (target is null)
            return false;

        if (!ReferenceEquals(target, _currentProfile))
        {
            if (IsActive)
            {
                bool seamlessHotSwap = _currentProfile.ControllerType == target.ControllerType &&
                                       _currentProfile.Direction == target.Direction;
                if (seamlessHotSwap)
                {
                    _currentProfile = target;
                    LoadProfileIntoEditor(_currentProfile);
                }
                else
                {
                    _engine.Stop($"Switching to '{target.Name}'...");
                    _currentProfile = target;
                    LoadProfileIntoEditor(_currentProfile);
                    _engine.Start(out _);
                }
            }
            else
            {
                _currentProfile = target;
                LoadProfileIntoEditor(_currentProfile);
            }

            OnPropertyChanged(nameof(SelectedProfile));
            ProfilesListChanged?.Invoke();
            OverlayConfigChanged?.Invoke();
        }

        StatusMessage = $"Switched to '{target.Name}' (F{slot}).";
        AddLog(StatusMessage);
        return true;
    }

    private void OnQuickSwitchHotkeyTriggered(int slot)
    {
        DispatchToUi(() => SwitchProfileByFunctionKey(slot));
    }

    private void ExportProfile()
    {
        SyncEngineProfile();
        var dialog = new SaveFileDialog
        {
            Filter = "JSON Profiles (*.json)|*.json",
            FileName = $"{_currentProfile.Name}.json",
            Title = "Export Remap Profile"
        };

        if (dialog.ShowDialog() == true)
        {
            _storage.ExportProfile(_currentProfile, dialog.FileName);
            AddLog($"Exported profile to {Path.GetFileName(dialog.FileName)}.");
        }
    }

    private void RefreshDriverStatus()
    {
        var status = RemapEngine.CheckDriverStatus();
        IsDriverInstalled = status.IsInstalled;
        DriverStatusText = status.Message;
    }

    private static void OpenViGEmDownload()
    {
        Process.Start(new ProcessStartInfo
        {
            FileName = "https://github.com/nefarius/ViGEmBus/releases/latest",
            UseShellExecute = true
        });
    }

    private void RefreshRunningProcesses()
    {
        RunningProcesses.Clear();
        try
        {
            var names = Process.GetProcesses()
                .Where(p =>
                {
                    try { return p.MainWindowHandle != IntPtr.Zero; }
                    catch { return false; }
                })
                .Select(p => p.ProcessName)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(n => n, StringComparer.OrdinalIgnoreCase);

            foreach (string name in names)
                RunningProcesses.Add(name);

            SelectedRunningProcess = RunningProcesses.FirstOrDefault();
        }
        catch
        {
            // Ignore process enumeration permission errors.
        }
    }

    private void AddSelectedProcessToTargets()
    {
        if (string.IsNullOrWhiteSpace(SelectedRunningProcess))
            return;

        if (!WindowFocusSettings.MatchesProcess(SelectedRunningProcess, TargetProcessNames))
        {
            TargetProcessNames = string.IsNullOrWhiteSpace(TargetProcessNames)
                ? SelectedRunningProcess
                : $"{TargetProcessNames.TrimEnd(',', ' ')}, {SelectedRunningProcess}";
        }
    }

    private void ApplyHotkeyPreset(bool ctrl, bool alt, bool shift, int vk)
    {
        _currentProfile.ToggleHotkey.RequireCtrl = ctrl;
        _currentProfile.ToggleHotkey.RequireAlt = alt;
        _currentProfile.ToggleHotkey.RequireShift = shift;
        _currentProfile.ToggleHotkey.VirtualKeyCode = vk;

        OnPropertyChanged(nameof(HotkeyRequireCtrl));
        OnPropertyChanged(nameof(HotkeyRequireAlt));
        OnPropertyChanged(nameof(HotkeyRequireShift));
        OnPropertyChanged(nameof(HotkeyVirtualKeyCode));
        OnPropertyChanged(nameof(HotkeyDisplayName));
        OnPropertyChanged(nameof(ActiveHotkeyHeaderValue));
        SyncEngineProfile();
        AddLog($"Stop hotkey set to {HotkeyDisplayName}.");
    }

    private void ApplyStartHotkeyPreset(bool ctrl, bool alt, bool shift, int vk)
    {
        _currentProfile.StartHotkey.Enabled = true;
        _currentProfile.StartHotkey.RequireCtrl = ctrl;
        _currentProfile.StartHotkey.RequireAlt = alt;
        _currentProfile.StartHotkey.RequireShift = shift;
        _currentProfile.StartHotkey.VirtualKeyCode = vk;

        OnPropertyChanged(nameof(StartHotkeyEnabled));
        OnPropertyChanged(nameof(StartHotkeyRequireCtrl));
        OnPropertyChanged(nameof(StartHotkeyRequireAlt));
        OnPropertyChanged(nameof(StartHotkeyRequireShift));
        OnPropertyChanged(nameof(StartHotkeyVirtualKeyCode));
        OnPropertyChanged(nameof(StartHotkeyDisplayName));
        OnPropertyChanged(nameof(ActiveHotkeyHeaderValue));
        SyncEngineProfile();
        AddLog($"Start hotkey set to {StartHotkeyDisplayName}.");
    }

    private void OnEngineActiveStateChanged(bool active, string message)
    {
        DispatchToUi(() =>
        {
            IsActive = active;
            IsPausedByFocus = _engine.IsPausedByFocus;
            StatusMessage = message;
            AddLog(message);
            OverlayConfigChanged?.Invoke();
        });
    }

    private void OnEngineStateUpdated(VirtualGamepadState state)
    {
        DispatchToUi(() =>
        {
            LeftStickX = state.LeftStickX;
            LeftStickY = state.LeftStickY;
            RightStickX = state.RightStickX;
            RightStickY = state.RightStickY;
            LeftTrigger = state.LeftTrigger;
            RightTrigger = state.RightTrigger;
            IsAdsActive = state.IsAdsActive;
            IsShiftLayerActive = state.IsShiftLayerActive;
            IsPausedByFocus = state.IsPausedByFocus;
            ActiveTargets = state.PressedTargets.ToArray();

            if (state.PressedTargets.Count == 0)
            {
                ActiveButtonsSummary = state.IsPausedByFocus ? "Paused (Target Window Unfocused)" : "None";
            }
            else
            {
                ActiveButtonsSummary = string.Join("  •  ",
                    state.PressedTargets.Select(t => GamepadTargetLabels.GetLabel(t, SelectedControllerType)));
            }

            OverlayConfigChanged?.Invoke();
        });
    }

    private void AddLog(string entry)
    {
        string timestamped = $"[{DateTime.Now:HH:mm:ss}] {entry}";
        ActivityLog.Insert(0, timestamped);
        while (ActivityLog.Count > 25)
            ActivityLog.RemoveAt(ActivityLog.Count - 1);
    }

    private void DispatchToUi(Action action)
    {
        if (_uiContext is not null)
            _uiContext.Post(_ => action(), null);
        else
            action();
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    private void OnPropertyChanged([CallerMemberName] string? name = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));

    public void Dispose()
    {
        _engine.ActiveStateChanged -= OnEngineActiveStateChanged;
        _engine.StateUpdated -= OnEngineStateUpdated;
        _engine.QuickSwitchHotkeyTriggered -= OnQuickSwitchHotkeyTriggered;
        _engine.Dispose();
    }
}
