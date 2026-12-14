using System;
using System.Collections.ObjectModel;
using System.Linq;
using BaibolyDesktop.Data;
using BaibolyDesktop.Models;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace BaibolyDesktop.ViewModels;

/// <summary>
/// Écran « Aina sy Fahasalamana » : méditation quotidienne du livret,
/// navigation par jour et par mois, lecture biblique cliquable.
/// Portage de AinaOfDayActivity + AinaMofonainaRepository.
/// </summary>
public partial class AinaViewModel : ObservableObject
{
    private readonly AinaRepository _repo = new();
    private readonly Action<string> _openReference;
    private bool _loaded;

    public AinaViewModel(Action<string> openReference)
    {
        _openReference = openReference;
    }

    [ObservableProperty] private AinaDay? _day;
    [ObservableProperty] private ObservableCollection<AinaDay> _monthDays = new();
    [ObservableProperty] private ObservableCollection<string> _monthChoices = new();
    [ObservableProperty] private string? _selectedMonth;
    [ObservableProperty] private string _status = "";

    [ObservableProperty] private double _textSize = 19;
    public double LineHeight => Math.Round(TextSize * 1.65, 1);
    partial void OnTextSizeChanged(double value) => OnPropertyChanged(nameof(LineHeight));

    public bool HasDay => Day is not null;
    public bool HasMonthDays => MonthDays.Count > 0;
    public bool HasStatus => Status.Length > 0;
    public string Title => Day?.ThemeSlogan ?? "AINA SY FAHASALAMANA";
    public string DateLabel => Day?.FormattedDate ?? "";
    public string BibleReference => Day?.BibleReference ?? "";
    public string Meditation => Day?.Meditation ?? "";
    public string MessageToday => Day?.MessageToday ?? "";
    public string Prayer => Day?.Prayer ?? "";
    public string Author => Day?.Author ?? "";
    public bool HasMeditation => !string.IsNullOrWhiteSpace(Meditation);
    public bool HasMessage => !string.IsNullOrWhiteSpace(MessageToday);
    public bool HasPrayer => !string.IsNullOrWhiteSpace(Prayer);
    public bool HasReference => !string.IsNullOrWhiteSpace(BibleReference);
    public bool HasAuthor => !string.IsNullOrWhiteSpace(Author);

    public void EnsureLoaded()
    {
        if (_loaded) return;
        _loaded = true;

        var months = _repo.GetMonths();
        MonthChoices = new ObservableCollection<string>(
            months.Select(m => $"{m.Year}-{m.Month:00} · {m.Label}".Trim(' ', '·')));
        SelectedMonth = MonthChoices.FirstOrDefault();

        if (MonthChoices.Count > 0) LoadMonth(0);
        else ShowDay(_repo.GetToday());
    }

    private List<(int Year, int Month, string Label)> _months = new();

    partial void OnSelectedMonthChanged(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return;
        var index = MonthChoices.IndexOf(value);
        if (index >= 0) LoadMonth(index);
    }

    private void LoadMonth(int index)
    {
        var months = _repo.GetMonths();
        if (index < 0 || index >= months.Count) return;
        _months = months;

        var month = months[index];
        var days = _repo.GetMonth(month.Year, month.Month);
        MonthDays = new ObservableCollection<AinaDay>(days);

        var currentDate = Day is null ? null : DateOnly.TryParse(Day.DateIso, out var d) ? d : (DateOnly?)null;
        var target = days.FirstOrDefault(x =>
                         currentDate is not null && x.DateIso == currentDate.Value.ToString("yyyy-MM-dd"))
                     ?? days.FirstOrDefault(x => x.DateIso == DateTime.Today.ToString("yyyy-MM-dd"))
                     ?? days.FirstOrDefault();

        ShowDay(target ?? _repo.GetToday());
    }

    private void ShowDay(AinaDay? day)
    {
        Day = day;
        Status = day is null ? "Tsy misy mofonaina hita." : "";

        OnPropertyChanged(nameof(HasDay));
        OnPropertyChanged(nameof(Title));
        OnPropertyChanged(nameof(DateLabel));
        OnPropertyChanged(nameof(BibleReference));
        OnPropertyChanged(nameof(Meditation));
        OnPropertyChanged(nameof(MessageToday));
        OnPropertyChanged(nameof(Prayer));
        OnPropertyChanged(nameof(Author));
        OnPropertyChanged(nameof(HasMeditation));
        OnPropertyChanged(nameof(HasMessage));
        OnPropertyChanged(nameof(HasPrayer));
        OnPropertyChanged(nameof(HasReference));
        OnPropertyChanged(nameof(HasAuthor));
    }

    partial void OnMonthDaysChanged(ObservableCollection<AinaDay> value) =>
        OnPropertyChanged(nameof(HasMonthDays));

    /// <summary>Le jour peut aussi être choisi dans la liste (binding direct).</summary>
    partial void OnDayChanged(AinaDay? value)
    {
        OnPropertyChanged(nameof(HasDay));
        OnPropertyChanged(nameof(Title));
        OnPropertyChanged(nameof(DateLabel));
        OnPropertyChanged(nameof(BibleReference));
        OnPropertyChanged(nameof(Meditation));
        OnPropertyChanged(nameof(MessageToday));
        OnPropertyChanged(nameof(Prayer));
        OnPropertyChanged(nameof(Author));
        OnPropertyChanged(nameof(HasMeditation));
        OnPropertyChanged(nameof(HasMessage));
        OnPropertyChanged(nameof(HasPrayer));
        OnPropertyChanged(nameof(HasReference));
        OnPropertyChanged(nameof(HasAuthor));
    }

    partial void OnStatusChanged(string value) => OnPropertyChanged(nameof(HasStatus));

    [RelayCommand]
    private void SelectDay(AinaDay? day)
    {
        if (day is not null) ShowDay(day);
    }

    [RelayCommand]
    private void NextDay()
    {
        if (Day is null || MonthDays.Count == 0) return;
        var index = MonthDays.IndexOf(Day);
        if (index >= 0 && index + 1 < MonthDays.Count) ShowDay(MonthDays[index + 1]);
    }

    [RelayCommand]
    private void PreviousDay()
    {
        if (Day is null || MonthDays.Count == 0) return;
        var index = MonthDays.IndexOf(Day);
        if (index > 0) ShowDay(MonthDays[index - 1]);
    }

    [RelayCommand]
    private void OpenReading()
    {
        if (Day is not null) _openReference(Day.ReadingReference);
    }

    [RelayCommand]
    private void IncreaseTextSize() => TextSize = Math.Min(34, TextSize + 1);

    [RelayCommand]
    private void DecreaseTextSize() => TextSize = Math.Max(16, TextSize - 1);

    [RelayCommand]
    private void Today()
    {
        var today = _repo.GetToday();
        if (today is null) return;
        var choiceIndex = MonthChoices
            .Select((choice, index) => (choice, index))
            .FirstOrDefault(item => item.choice.StartsWith(
                today.DateIso[..7], StringComparison.Ordinal)).index;
        if (choiceIndex > 0) SelectedMonth = MonthChoices[choiceIndex];
        ShowDay(today);
    }
}
