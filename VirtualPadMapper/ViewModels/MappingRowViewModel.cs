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
    private ControllerType _controllerType;

    public MappingRowViewModel(MappingEntry entry, ControllerType controllerType)
    {
        _source = entry.Source;
        _target = entry.Target;
        _suppressOriginal = entry.SuppressOriginal;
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

    public void SetControllerType(ControllerType type)
    {
        if (_controllerType != type)
        {
            _controllerType = type;
            OnPropertyChanged(nameof(TargetDisplayName));
        }
    }

    public MappingEntry ToModel() => new(_source, _target, _suppressOriginal);

    public event PropertyChangedEventHandler? PropertyChanged;

    private void OnPropertyChanged([CallerMemberName] string? name = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}
