using System.ComponentModel;
using System.Runtime.CompilerServices;
using VirtualPadMapper.Models;

namespace VirtualPadMapper.ViewModels;

public sealed class TargetOption
{
    public GamepadTarget Target { get; }
    public string Label { get; }

    public TargetOption(GamepadTarget target, ControllerType controllerType)
    {
        Target = target;
        Label = GamepadTargetLabels.GetLabel(target, controllerType);
    }

    public override string ToString() => Label;
}

public sealed class MappingRowViewModel : INotifyPropertyChanged
{
    private InputSource _source;
    private GamepadTarget _target;
    private bool _suppressOriginal;
    private BindingMode _mode;
    private int _turboRateHz;
    private bool _shiftLayerOnly;
    private ActivatorType _activator;
    private double _triggerDepth;
    private ControllerType _controllerType;

    public MappingRowViewModel(MappingEntry entry, ControllerType controllerType)
    {
        _source = entry.Source;
        _target = entry.Target;
        _suppressOriginal = entry.SuppressOriginal;
        _mode = entry.Mode;
        _turboRateHz = Math.Clamp(entry.TurboRateHz, 1, 30);
        _shiftLayerOnly = entry.ShiftLayerOnly;
        _activator = entry.Activator;
        _triggerDepth = Math.Clamp(entry.TriggerDepth, 0.1, 1.0);
        _controllerType = controllerType;
    }

    public InputSource Source
    {
        get => _source;
        set
        {
            if (!Equals(_source, value))
            {
                _source = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(InputDisplayName));
            }
        }
    }

    public string InputDisplayName => _source.DisplayName;

    public GamepadTarget Target
    {
        get => _target;
        set
        {
            if (_target != value)
            {
                _target = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(TargetDisplayName));
            }
        }
    }

    public string TargetDisplayName => GamepadTargetLabels.GetLabel(_target, _controllerType);

    public bool SuppressOriginal
    {
        get => _suppressOriginal;
        set
        {
            if (_suppressOriginal != value)
            {
                _suppressOriginal = value;
                OnPropertyChanged();
            }
        }
    }

    public BindingMode Mode
    {
        get => _mode;
        set
        {
            if (_mode != value)
            {
                _mode = value;
                OnPropertyChanged();
            }
        }
    }

    public int TurboRateHz
    {
        get => _turboRateHz;
        set
        {
            int clamped = Math.Clamp(value, 1, 30);
            if (_turboRateHz != clamped)
            {
                _turboRateHz = clamped;
                OnPropertyChanged();
            }
        }
    }

    public bool ShiftLayerOnly
    {
        get => _shiftLayerOnly;
        set
        {
            if (_shiftLayerOnly != value)
            {
                _shiftLayerOnly = value;
                OnPropertyChanged();
            }
        }
    }

    public ActivatorType Activator
    {
        get => _activator;
        set
        {
            if (_activator != value)
            {
                _activator = value;
                OnPropertyChanged();
            }
        }
    }

    public double TriggerDepth
    {
        get => _triggerDepth;
        set
        {
            double clamped = Math.Round(Math.Clamp(value, 0.1, 1.0), 2);
            if (Math.Abs(_triggerDepth - clamped) > 0.001)
            {
                _triggerDepth = clamped;
                OnPropertyChanged();
            }
        }
    }

    public void SetControllerType(ControllerType type)
    {
        if (_controllerType != type)
        {
            _controllerType = type;
            OnPropertyChanged(nameof(TargetDisplayName));
        }
    }

    public MappingEntry ToModel() =>
        new(_source, _target, _suppressOriginal, _mode, _turboRateHz, _shiftLayerOnly, _activator, _triggerDepth);

    public event PropertyChangedEventHandler? PropertyChanged;

    private void OnPropertyChanged([CallerMemberName] string? name = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}
