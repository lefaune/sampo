using System.Collections.ObjectModel;
using System.Windows.Input;
using Sampo.Core.Display;
using Sampo.Core.Engine;
using Sampo.Core.Settings;
using Sampo.Presentation.Localization;
using Sampo.Presentation.Mvvm;

namespace Sampo.Presentation.ViewModels;

/// <summary>A time of day in the list.</summary>
public sealed class TimeOfDayViewModel
{
    internal TimeOfDayViewModel(RotationViewModel owner, TimeOnly time, string text)
    {
        Time = time;
        Label = text;
        Text = owner.Text;
        RemoveCommand = new RelayCommand(() => owner.RemoveTime(time));
    }

    public TimeOnly Time { get; }

    /// <summary>The time written for the language, such as 07:30 or 7:30 AM.</summary>
    public string Label { get; }

    public UiText Text { get; }

    public ICommand RemoveCommand { get; }
}

/// <summary>When the wallpaper changes, and how monitors share images.</summary>
public sealed class RotationViewModel : ObservableObject
{
    /// <summary>Fit choices in the order of <see cref="FitNames"/>.</summary>
    internal static readonly WallpaperFit[] Fits = { WallpaperFit.Fill, WallpaperFit.Fit, WallpaperFit.Stretch, WallpaperFit.Center, WallpaperFit.Tile };

    /// <summary>Display choices in the order of <see cref="DisplayModeNames"/>.</summary>
    internal static readonly MultiMonitorMode[] DisplayModes = { MultiMonitorMode.DifferentPerMonitor, MultiMonitorMode.SameOnAll, MultiMonitorMode.Span };

    private readonly SampoController _controller;
    private bool _loading;
    private TimeSpan _newTime = new(8, 0, 0);

    internal RotationViewModel(SampoController controller, UiText text)
    {
        _controller = controller;
        Text = text;
        Interval = new DurationEditor(v => Change(s => s.Rotation.Interval = v));
        RandomMin = new DurationEditor(v => Change(s =>
        {
            s.Rotation.RandomMin = v;
            s.Rotation.RandomMax = v > s.Rotation.RandomMax ? v : s.Rotation.RandomMax;
        }));
        RandomMax = new DurationEditor(v => Change(s =>
        {
            s.Rotation.RandomMax = v;
            s.Rotation.RandomMin = v < s.Rotation.RandomMin ? v : s.Rotation.RandomMin;
        }));
        AddTimeCommand = new RelayCommand(AddTime);
    }

    public UiText Text { get; }

    private SampoSettings Settings => _controller.Settings;

    public bool IsInterval
    {
        get => Settings.Rotation.Mode == RotationMode.Interval;
        set => SetMode(value, RotationMode.Interval);
    }

    public bool IsRandom
    {
        get => Settings.Rotation.Mode == RotationMode.Random;
        set => SetMode(value, RotationMode.Random);
    }

    public bool IsOnDemand
    {
        get => Settings.Rotation.Mode == RotationMode.OnDemand;
        set => SetMode(value, RotationMode.OnDemand);
    }

    public DurationEditor Interval { get; }

    public DurationEditor RandomMin { get; }

    public DurationEditor RandomMax { get; }

    public IReadOnlyList<string> UnitNames => new[] { Text.UnitSeconds, Text.UnitMinutes, Text.UnitHours, Text.UnitDays };

    public bool Paused
    {
        get => Settings.Rotation.Paused;
        set => Change(s => s.Rotation.Paused = value);
    }

    public bool RestartTimerAfterChange
    {
        get => Settings.Rotation.RestartTimerAfterChange;
        set => Change(s => s.Rotation.RestartTimerAfterChange = value);
    }

    public bool OnLogon
    {
        get => Settings.Triggers.OnLogon;
        set => Change(s => s.Triggers.OnLogon = value);
    }

    public bool OnUnlock
    {
        get => Settings.Triggers.OnUnlock;
        set => Change(s => s.Triggers.OnUnlock = value);
    }

    public bool OnDisplayChange
    {
        get => Settings.Triggers.OnDisplayChange;
        set => Change(s => s.Triggers.OnDisplayChange = value);
    }

    public bool OnResume
    {
        get => Settings.Triggers.OnResume;
        set => Change(s => s.Triggers.OnResume = value);
    }

    public ObservableCollection<TimeOfDayViewModel> TimesOfDay { get; } = new();

    public bool HasNoTimesOfDay => TimesOfDay.Count == 0;

    /// <summary>The time in the picker next to the Add button. A TimePicker works with TimeSpan.</summary>
    public TimeSpan NewTime
    {
        get => _newTime;
        set => SetProperty(ref _newTime, value);
    }

    public ICommand AddTimeCommand { get; }

    public IReadOnlyList<string> DisplayModeNames => new[] { Text.DisplayDifferent, Text.DisplaySame, Text.DisplaySpan };

    /// <summary>0 a different image per monitor, 1 the same image on all, 2 one image across all.</summary>
    public int DisplayModeIndex
    {
        get => Array.IndexOf(DisplayModes, Settings.Display.Mode);
        set
        {
            if (value >= 0 && value < DisplayModes.Length)
            {
                Change(s => s.Display.Mode = DisplayModes[value]);
            }
        }
    }

    public IReadOnlyList<string> FitNames => new[] { Text.FitFill, Text.FitFit, Text.FitStretch, Text.FitCenter, Text.FitTile };

    public int FitIndex
    {
        get => Math.Max(0, Array.IndexOf(Fits, Settings.Display.Fit));
        set
        {
            if (value >= 0 && value < Fits.Length)
            {
                Change(s => s.Display.Fit = Fits[value]);
            }
        }
    }

    /// <summary>Fit does not apply when one image spans every monitor.</summary>
    public bool FitApplies => Settings.Display.Mode != MultiMonitorMode.Span;

    /// <summary>Reads the settings again (after a change from the tray or another page).</summary>
    public void Reload()
    {
        _loading = true;
        try
        {
            Interval.Load(Settings.Rotation.Interval);
            RandomMin.Load(Settings.Rotation.RandomMin);
            RandomMax.Load(Settings.Rotation.RandomMax);
            TimesOfDay.Clear();
            foreach (var time in Settings.Triggers.TimesOfDay)
            {
                TimesOfDay.Add(new TimeOfDayViewModel(this, time, time.ToString("t", Text.Culture)));
            }

            OnPropertyChanged(string.Empty);
        }
        finally
        {
            _loading = false;
        }
    }

    internal void RefreshTexts()
    {
        Reload();
        Interval.RefreshUnit();
        RandomMin.RefreshUnit();
        RandomMax.RefreshUnit();
    }

    internal void RemoveTime(TimeOnly time) => Change(s => s.Triggers.TimesOfDay.Remove(time));

    private void AddTime()
    {
        var time = new TimeOnly(NewTime.Hours, NewTime.Minutes);
        Change(s =>
        {
            if (!s.Triggers.TimesOfDay.Contains(time))
            {
                s.Triggers.TimesOfDay.Add(time);
            }
        });
    }

    private void SetMode(bool selected, RotationMode mode)
    {
        // Radio buttons send false for the one being left; only the one being chosen counts.
        if (selected)
        {
            Change(s => s.Rotation.Mode = mode);
        }
    }

    private void Change(Action<SampoSettings> change)
    {
        if (_loading)
        {
            return;
        }

        _controller.UpdateSettings(change);
    }
}
