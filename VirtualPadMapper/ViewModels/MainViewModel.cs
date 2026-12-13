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
    private readonly ProfileStorageService _storage = new();
    private readonly SynchronizationContext? _uiContext;

    private RemapProfile _currentProfile = RemapProfile.CreateDefaultFpsProfile();
    private MappingRowViewModel? _capturingRow;
    private GamepadTarget? _capturingTargetFromDiagram;
    private bool _isAddingNewMapping;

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

    public ObservableCollection<RemapProfile> Profiles { get; } = [];
    public ObservableCollection<MappingRowViewModel> Mappings { get; } = [];
    public ObservableCollection<InputSource> InputSourceOptions { get; } = [];
    public ObservableCollection<TargetOption> TargetOptions { get; } = [];
    public ObservableCollection<string> ActivityLog { get; } = [];
    public ObservableCollection<string> RunningProcesses { get; } = [];

    public IReadOnlyList<ControllerTypeOption> ControllerTypeOptions { get; } =
    [
        new(ControllerType.Xbox360, "Xbox"),
        new(ControllerType.DualShock4, "DualShock")
    ];
    public IReadOnlyList<ControllerType> ControllerTypes { get; } = [ControllerType.Xbox360, ControllerType.DualShock4];
    public IReadOnlyList<DeadzoneShape> DeadzoneShapes { get; } = [DeadzoneShape.Circular, DeadzoneShape.Axial];
    public IReadOnlyList<StickTarget> StickTargets { get; } = [StickTarget.RightStick, StickTarget.LeftStick];
    public IReadOnlyList<BindingMode> BindingModes { get; } = [BindingMode.Hold, BindingMode.Toggle, BindingMode.Turbo];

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
        new(0x08, "Backspace"),
        new(0x7B, "F12"),
        new(0x7A, "F11"),
        new(0x79, "F10"),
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

    public event Action? BindingsChanged;
    public event Action? OverlayConfigChanged;
    public event Action? ProfilesListChanged;

    public ICommand ToggleRemappingCommand { get; }
    public ICommand AddMappingCommand { get; }
    public ICommand RebindMappingCommand { get; }
    public ICommand RemoveMappingCommand { get; }
    public ICommand CancelCaptureCommand { get; }
    public ICommand ResetFpsDefaultsCommand { get; }
    public ICommand SaveProfileCommand { get; }
    public ICommand NewProfileCommand { get; }
    public ICommand ImportProfileCommand { get; }
    public ICommand ExportProfileCommand { get; }
    public ICommand RefreshDriverCommand { get; }
    public ICommand InstallDriverCommand { get; }
    public ICommand RefreshProcessesCommand { get; }
    public ICommand AddTargetProcessCommand { get; }
    public ICommand PresetCtrlAltEndCommand { get; }
    public ICommand PresetCtrlAltBackspaceCommand { get; }
    public ICommand PresetF12Command { get; }

    public MainViewModel()
    {
        _uiContext = SynchronizationContext.Current;

        ToggleRemappingCommand = new RelayCommand(ToggleRemapping);
        AddMappingCommand = new RelayCommand(BeginAddMapping);
        RebindMappingCommand = new RelayCommand(p => BeginRebind(p as MappingRowViewModel));
        RemoveMappingCommand = new RelayCommand(p => RemoveMapping(p as MappingRowViewModel));
        CancelCaptureCommand = new RelayCommand(CancelCapture);
        ResetFpsDefaultsCommand = new RelayCommand(ResetToFpsDefaults);
        SaveProfileCommand = new RelayCommand(SaveCurrentProfile);
        NewProfileCommand = new RelayCommand(CreateNewProfile);
        ImportProfileCommand = new RelayCommand(ImportProfile);
        ExportProfileCommand = new RelayCommand(ExportProfile);
        RefreshDriverCommand = new RelayCommand(RefreshDriverStatus);
        InstallDriverCommand = new RelayCommand(OpenViGEmDownload);
        RefreshProcessesCommand = new RelayCommand(RefreshRunningProcesses);
        AddTargetProcessCommand = new RelayCommand(AddSelectedProcessToTargets);

        PresetCtrlAltEndCommand = new RelayCommand(() => ApplyHotkeyPreset(true, true, false, 0x23));
        PresetCtrlAltBackspaceCommand = new RelayCommand(() => ApplyHotkeyPreset(true, true, false, 0x08));
        PresetF12Command = new RelayCommand(() => ApplyHotkeyPreset(false, false, false, 0x7B));

        _engine.ActiveStateChanged += OnEngineActiveStateChanged;
        _engine.StateUpdated += OnEngineStateUpdated;

        PopulateInputSourceOptions();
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

    public bool IsCapturing { get => _isCapturing; private set { if (_isCapturing != value) { _isCapturing = value; OnPropertyChanged(); } } }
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
        set { _currentProfile.MouseAim.SensitivityX = Math.Round(value, 2); OnPropertyChanged(); NotifyMouseAimChanged(); }
    }

    public double MouseSensitivityY
    {
        get => _currentProfile.MouseAim.SensitivityY;
        set { _currentProfile.MouseAim.SensitivityY = Math.Round(value, 2); OnPropertyChanged(); NotifyMouseAimChanged(); }
    }

    public double MouseAntiDeadzone
    {
        get => _currentProfile.MouseAim.AntiDeadzone;
        set
        {
            _currentProfile.MouseAim.AntiDeadzone = Math.Round(Math.Clamp(value, 0.0, 0.7), 2);
            OnPropertyChanged();
            OnPropertyChanged(nameof(MouseAntiDeadzonePercent));
            NotifyMouseAimChanged();
        }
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
        set { _currentProfile.MouseAim.ResponseCurve = Math.Round(value, 2); OnPropertyChanged(); NotifyMouseAimChanged(); }
    }

    public double MouseSmoothing
    {
        get => _currentProfile.MouseAim.Smoothing;
        set { _currentProfile.MouseAim.Smoothing = Math.Round(value, 2); OnPropertyChanged(); NotifyMouseAimChanged(); }
    }

    public double MouseMaxDelta
    {
        get => _currentProfile.MouseAim.MaxDeltaForFullDeflection;
        set { _currentProfile.MouseAim.MaxDeltaForFullDeflection = Math.Round(value, 0); OnPropertyChanged(); NotifyMouseAimChanged(); }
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
            _currentProfile.MouseAim.AdsSensitivityMultiplier = Math.Round(Math.Clamp(value, 0.1, 2.0), 2);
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
        set { _currentProfile.ToggleHotkey.RequireCtrl = value; OnPropertyChanged(); OnPropertyChanged(nameof(HotkeyDisplayName)); SyncEngineProfile(); }
    }

    public bool HotkeyRequireAlt
    {
        get => _currentProfile.ToggleHotkey.RequireAlt;
        set { _currentProfile.ToggleHotkey.RequireAlt = value; OnPropertyChanged(); OnPropertyChanged(nameof(HotkeyDisplayName)); SyncEngineProfile(); }
    }

    public bool HotkeyRequireShift
    {
        get => _currentProfile.ToggleHotkey.RequireShift;
        set { _currentProfile.ToggleHotkey.RequireShift = value; OnPropertyChanged(); OnPropertyChanged(nameof(HotkeyDisplayName)); SyncEngineProfile(); }
    }

    public int HotkeyVirtualKeyCode
    {
        get => _currentProfile.ToggleHotkey.VirtualKeyCode;
        set { _currentProfile.ToggleHotkey.VirtualKeyCode = value; OnPropertyChanged(); OnPropertyChanged(nameof(HotkeyDisplayName)); SyncEngineProfile(); }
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
        _capturingRow = null;
        _capturingTargetFromDiagram = target;
        IsCapturing = true;
        string label = GamepadTargetLabels.GetLabel(target, SelectedControllerType);
        CaptureBannerText = $"Press any keyboard key, mouse button, or scroll wheel to bind [{label}]...";
        _engine.StartCapture(OnInputCaptured);
    }

    private void LoadProfiles()
    {
        Profiles.Clear();
        foreach (var profile in _storage.LoadAllProfiles())
            Profiles.Add(profile);

        _currentProfile = Profiles[0];
        LoadProfileIntoEditor(_currentProfile);
        OnPropertyChanged(nameof(SelectedProfile));
        ProfilesListChanged?.Invoke();
    }

    private void LoadProfileIntoEditor(RemapProfile profile)
    {
        RebuildTargetOptions();
        ClearMappingRows();
        foreach (var entry in profile.Mappings)
            AddMappingRow(entry, profile.ControllerType);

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
                     0x26, 0x28, 0x25, 0x27, // Arrows
                     0x2D, 0x2E, 0x24, 0x23, 0x21, 0x22, // Insert, Delete, Home, End, PageUp, PageDown
                     0xC0, 0xBD, 0xBB, 0xDB, 0xDD, 0xDC, 0xBA, 0xDE, 0xBC, 0xBE, 0xBF // Punctuation
                 })
        {
            InputSourceOptions.Add(InputSource.FromKey(vk));
        }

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
            or nameof(MappingRowViewModel.ShiftLayerOnly))
        {
            SyncEngineProfile();
        }
    }

    private void SyncEngineProfile()
    {
        _currentProfile.Mappings = Mappings.Select(m => m.ToModel()).ToList();
        _engine.SetProfile(_currentProfile);
        BindingsChanged?.Invoke();
    }

    private void BeginAddMapping()
    {
        _isAddingNewMapping = true;
        _capturingRow = null;
        _capturingTargetFromDiagram = null;
        IsCapturing = true;
        CaptureBannerText = "Press any keyboard key, mouse button, or scroll wheel to add a mapping...";
        _engine.StartCapture(OnInputCaptured);
    }

    private void BeginRebind(MappingRowViewModel? row)
    {
        if (row is null) return;
        _isAddingNewMapping = false;
        _capturingTargetFromDiagram = null;
        _capturingRow = row;
        IsCapturing = true;
        CaptureBannerText = $"Press new key, mouse button, or scroll wheel for [{row.TargetDisplayName}]...";
        _engine.StartCapture(OnInputCaptured);
    }

    private void OnInputCaptured(InputSource source)
    {
        DispatchToUi(() =>
        {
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
            SyncEngineProfile();
        });
    }

    private void CancelCapture()
    {
        _engine.CancelCapture();
        IsCapturing = false;
        CaptureBannerText = string.Empty;
        _capturingRow = null;
        _capturingTargetFromDiagram = null;
        _isAddingNewMapping = false;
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
        _storage.SaveProfile(_currentProfile);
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
        Profiles.Add(newProfile);
        SelectedProfile = newProfile;
        AddLog($"Created profile '{newProfile.Name}'.");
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
                Profiles.Add(imported);
                SelectedProfile = imported;
                AddLog($"Imported profile '{imported.Name}'.");
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Could not import profile: {ex.Message}", "Import Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }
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
        SyncEngineProfile();
        AddLog($"Toggle hotkey set to {HotkeyDisplayName}.");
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
        _engine.Dispose();
    }
}
