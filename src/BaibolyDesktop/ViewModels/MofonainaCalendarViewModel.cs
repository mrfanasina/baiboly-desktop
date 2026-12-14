using System;
using System.Collections.ObjectModel;
using System.Linq;
using BaibolyDesktop.Data;
using BaibolyDesktop.Models;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace BaibolyDesktop.ViewModels;

/// <summary>
/// Calendrier et liste annuelle Mofonaina / Perikopa.
/// Portage de MofonainaCalendarActivity / MofonainaYearlyListActivity :
/// deux modes (lectures du jour, perikopa), navigation par mois et par année.
/// </summary>
public partial class MofonainaCalendarViewModel : ObservableObject
{
    private readonly BibleDatabase _db = new();
    private readonly Action<string> _openReference;

    public MofonainaCalendarViewModel(Action<string> openReference)
    {
        _openReference = openReference;
        var year = _db.GetReadingYear();
        _year = year > 0 ? year : DateTime.Today.Year;
        _month = DateTime.Today;
        _seasons = _db.GetSeasons();
        LoadCalendar();
    }

    private DateTime _month;
    private int _year;
    private readonly List<(string Season, string Start, string End)> _seasons;

    [ObservableProperty] private bool _isOpen;
    [ObservableProperty] private bool _isPerikopaMode;
    [ObservableProperty] private bool _isYearly;
    [ObservableProperty] private string _monthTitle = "";
    [ObservableProperty] private ObservableCollection<MofonainaCalendarDay> _days = new();
    [ObservableProperty] private ObservableCollection<MofonainaYearEntry> _yearEntries = new();
    [ObservableProperty] private string _status = "";

    public bool IsCalendarMode => !IsPerikopaMode;
    public bool HasDays => Days.Count > 0;
    public bool HasYearEntries => YearEntries.Count > 0;
    public string ModeLabel => IsPerikopaMode ? "Perikopa" : "Mofonaina";

    public string[] WeekDays { get; } = { "Al", "Ta", "Ar", "Al", "Za", "Sa", "Su" };

    partial void OnIsOpenChanged(bool value)
    {
        if (value) Reload();
    }

    partial void OnIsPerikopaModeChanged(bool value)
    {
        OnPropertyChanged(nameof(IsCalendarMode));
        OnPropertyChanged(nameof(ModeLabel));
        Reload();
    }

    partial void OnIsYearlyChanged(bool value)
    {
        if (value) LoadYear();
        else LoadCalendar();
    }

    partial void OnDaysChanged(ObservableCollection<MofonainaCalendarDay> value) =>
        OnPropertyChanged(nameof(HasDays));

    partial void OnYearEntriesChanged(ObservableCollection<MofonainaYearEntry> value) =>
        OnPropertyChanged(nameof(HasYearEntries));

    private void Reload()
    {
        if (IsYearly) LoadYear();
        else LoadCalendar();
    }

    [RelayCommand]
    private void ToggleMode() => IsPerikopaMode = !IsPerikopaMode;

    [RelayCommand]
    private void ToggleYearly() => IsYearly = !IsYearly;

    [RelayCommand]
    private void PreviousMonth()
    {
        _month = _month.AddMonths(-1);
        IsYearly = false;
        LoadCalendar();
    }

    [RelayCommand]
    private void NextMonth()
    {
        _month = _month.AddMonths(1);
        IsYearly = false;
        LoadCalendar();
    }

    [RelayCommand]
    private void Today()
    {
        _month = DateTime.Today;
        var year = _db.GetReadingYear();
        _year = year > 0 ? year : DateTime.Today.Year;
        IsYearly = false;
        LoadCalendar();
    }

    [RelayCommand]
    private void PreviousYear()
    {
        _year--;
        LoadYear();
    }

    [RelayCommand]
    private void NextYear()
    {
        _year++;
        LoadYear();
    }

    // =========================================================
    // CALENDRIER DU MOIS
    // =========================================================

    private void LoadCalendar()
    {
        MonthTitle = $"{BibleDatabase.MalagasyMonthName(_month.Month)} {_month.Year}";
        var days = new List<MofonainaCalendarDay>();
        var first = new DateTime(_month.Year, _month.Month, 1);
        var offset = ((int)first.DayOfWeek + 6) % 7;
        for (var i = 0; i < offset; i++)
            days.Add(new MofonainaCalendarDay { IsEmpty = true });

        var readingMap = _db.GetReadingsForMonth(_month.Year, _month.Month);
        var perikopaMap = _db.GetPerikopaForMonth(_month.Year, _month.Month);
        var count = DateTime.DaysInMonth(_month.Year, _month.Month);
        var today = DateTime.Today;

        for (var day = 1; day <= count; day++)
        {
            var date = new DateTime(_month.Year, _month.Month, day);
            readingMap.TryGetValue(day, out var reading);
            perikopaMap.TryGetValue(day, out var perikopa);
            var iso = date.ToString("yyyy-MM-dd");
            var season = SeasonFor(iso);

            days.Add(new MofonainaCalendarDay
            {
                Date = date,
                DayNumber = day,
                IsToday = date == today,
                Reading = IsPerikopaMode
                    ? perikopa?.Readings.FirstOrDefault() ?? ""
                    : reading ?? "",
                PerikopaName = perikopa?.Name ?? "",
                Season = season,
                SeasonColor = SeasonColor(season)
            });
        }

        // Complète la dernière semaine pour garder une grille rectangulaire.
        while (days.Count % 7 != 0)
            days.Add(new MofonainaCalendarDay { IsEmpty = true });

        Days = new ObservableCollection<MofonainaCalendarDay>(days);
        Status = IsPerikopaMode
            ? $"{perikopaMap.Count} perikopa amin'ity volana ity"
            : $"{readingMap.Count} vakiteny amin'ity volana ity";
    }

    private string SeasonFor(string iso)
    {
        foreach (var season in _seasons)
        {
            if (string.IsNullOrEmpty(season.Start) || string.IsNullOrEmpty(season.End)) continue;
            if (string.CompareOrdinal(iso, season.Start) >= 0 &&
                string.CompareOrdinal(iso, season.End) <= 0)
                return season.Season;
        }
        return "";
    }

    public static string SeasonColor(string? season) => season?.Trim().ToLowerInvariant() switch
    {
        "advento" or "advent" => "#218A3A",
        "krismasy" or "noely" or "christmas" => "#2A87C8",
        "karemy" or "careme" => "#6C3174",
        "paska" or "paques" => "#C89B2A",
        "pentekosta" or "pentecote" => "#E4472E",
        "epifania" or "epiphanie" => "#2A87C8",
        _ => "#355C4A"
    };

    // =========================================================
    // LISTE ANNUELLE
    // =========================================================

    private void LoadYear()
    {
        MonthTitle = _year.ToString();
        var entries = new List<MofonainaYearEntry>();
        var themes = _db.GetLohahevitraForYear(_year);
        var today = DateTime.Today;

        for (var month = 1; month <= 12; month++)
        {
            var key = $"{_year}-{month:00}";
            themes.TryGetValue(key, out var theme);
            var monthLabel = $"{BibleDatabase.MalagasyMonthName(month)} {_year}";

            if (IsPerikopaMode)
            {
                var perikopa = _db.GetPerikopaForMonth(_year, month);
                if (perikopa.Count == 0) continue;
                entries.Add(new MofonainaYearEntry
                {
                    IsHeader = true,
                    MonthLabel = monthLabel,
                    Theme = theme ?? ""
                });
                foreach (var (day, item) in perikopa.OrderBy(p => p.Key))
                {
                    var date = new DateTime(_year, month, day);
                    var iso = date.ToString("yyyy-MM-dd");
                    var season = SeasonFor(iso);
                    entries.Add(new MofonainaYearEntry
                    {
                        DateLabel = $"{item.Name} · {day:00}/{month:00}",
                        Reading = item.Readings.FirstOrDefault() ?? "",
                        PerikopaName = item.Name,
                        SeasonColor = SeasonColor(season),
                        IsToday = date == today
                    });
                }
            }
            else
            {
                var readings = _db.GetReadingsForMonth(_year, month);
                if (readings.Count == 0) continue;
                entries.Add(new MofonainaYearEntry
                {
                    IsHeader = true,
                    MonthLabel = monthLabel,
                    Theme = theme ?? ""
                });
                foreach (var (day, reading) in readings.OrderBy(r => r.Key))
                {
                    var date = new DateTime(_year, month, day);
                    var iso = date.ToString("yyyy-MM-dd");
                    entries.Add(new MofonainaYearEntry
                    {
                        DateLabel = $"{date.Day:00}/{month:00} {BibleDatabase.MalagasyMonthName(month)}",
                        Reading = reading,
                        SeasonColor = SeasonColor(SeasonFor(iso)),
                        IsToday = date == today
                    });
                }
            }
        }

        YearEntries = new ObservableCollection<MofonainaYearEntry>(entries);
        Status = entries.Count == 0
            ? "Tsy misy votoaty amin'ity taona ity."
            : $"{entries.Count(e => !e.IsHeader)} andro";
    }

    // =========================================================
    // OUVERTURE
    // =========================================================

    [RelayCommand]
    private void OpenDay(MofonainaCalendarDay? day)
    {
        if (day is null || day.IsEmpty || string.IsNullOrWhiteSpace(day.Reading))
        {
            Status = "Tsy misy vakiteny androany.";
            return;
        }
        _openReference(day.Reading);
    }

    [RelayCommand]
    private void OpenEntry(MofonainaYearEntry? entry)
    {
        if (entry is null || entry.IsHeader || string.IsNullOrWhiteSpace(entry.Reading)) return;
        _openReference(entry.Reading);
    }

    [RelayCommand]
    private void Close() => IsOpen = false;
}
