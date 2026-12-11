using Sampo.Presentation.Mvvm;

namespace Sampo.Presentation.ViewModels;

/// <summary>A duration typed as an amount and a unit: "15" + "minutes".</summary>
public sealed class DurationEditor : ObservableObject
{
    /// <summary>Seconds, minutes, hours, days, in the order of the unit list.</summary>
    internal static readonly TimeSpan[] Units = { TimeSpan.FromSeconds(1), TimeSpan.FromMinutes(1), TimeSpan.FromHours(1), TimeSpan.FromDays(1) };

    private readonly Action<TimeSpan> _changed;
    private double _amount = 1;
    private int _unitIndex = 1;
    private bool _loading;

    internal DurationEditor(Action<TimeSpan> changed)
    {
        _changed = changed;
    }

    public double Amount
    {
        get => _amount;
        set
        {
            // A NumberBox gives NaN when emptied: keep the last value.
            if (double.IsNaN(value) || double.IsInfinity(value) || value <= 0)
            {
                OnPropertyChanged();
                return;
            }

            if (SetProperty(ref _amount, value))
            {
                Commit();
            }
        }
    }

    /// <summary>0 seconds, 1 minutes, 2 hours, 3 days.</summary>
    public int UnitIndex
    {
        get => _unitIndex;
        set
        {
            // A ComboBox gives -1 while its list is replaced (language change): ignore it.
            if (value < 0 || value >= Units.Length)
            {
                return;
            }

            if (SetProperty(ref _unitIndex, value))
            {
                Commit();
            }
        }
    }

    public TimeSpan Value => TimeSpan.FromTicks((long)Math.Round(_amount * Units[_unitIndex].Ticks));

    /// <summary>Shows a value in the largest unit that holds it exactly: 90 minutes, not 1.5 hours.</summary>
    internal void Load(TimeSpan value)
    {
        var unit = Units.Length - 1;
        while (unit > 0 && (value.Ticks % Units[unit].Ticks != 0 || value < Units[unit]))
        {
            unit--;
        }

        _loading = true;
        try
        {
            _unitIndex = unit;
            _amount = (double)value.Ticks / Units[unit].Ticks;
            OnPropertyChanged(nameof(UnitIndex));
            OnPropertyChanged(nameof(Amount));
        }
        finally
        {
            _loading = false;
        }
    }

    /// <summary>Raises UnitIndex again after the list of unit names was replaced.</summary>
    internal void RefreshUnit() => OnPropertyChanged(nameof(UnitIndex));

    private void Commit()
    {
        if (!_loading)
        {
            _changed(Value);
        }
    }
}
