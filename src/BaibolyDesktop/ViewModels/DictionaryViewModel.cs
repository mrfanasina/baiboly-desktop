using System;
using System.Collections.ObjectModel;
using System.Linq;
using BaibolyDesktop.Data;
using BaibolyDesktop.Models;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace BaibolyDesktop.ViewModels;

/// <summary>
/// Écran Dictionnaire biblique : recherche, fiche détaillée et liste des
/// versets où la vedette apparaît. Portage de DictionaryListActivity /
/// DictionaryDetailActivity / DictionaryService.
/// </summary>
public partial class DictionaryViewModel : ObservableObject
{
    private readonly DictionaryRepository _repo = new();
    private readonly Action<string> _openReference;
    private bool _loaded;

    public DictionaryViewModel(Action<string> openReference)
    {
        _openReference = openReference;
    }

    [ObservableProperty] private string _query = "";
    [ObservableProperty] private ObservableCollection<DictionaryEntry> _results = new();
    [ObservableProperty] private DictionaryEntry? _selectedEntry;
    [ObservableProperty] private ObservableCollection<DictionaryOccurrence> _occurrences = new();
    [ObservableProperty] private string _status = "";
    [ObservableProperty] private DictionaryEntry? _dailyWord;

    public bool HasResults => Results.Count > 0;
    public bool HasSelection => SelectedEntry is not null;
    public bool HasOccurrences => Occurrences.Count > 0;
    public bool HasStatus => Status.Length > 0;
    public bool HasDailyWord => DailyWord is not null && !HasSelection;

    public string EntryTitle => SelectedEntry?.DisplayHeadword ?? "";
    public string EntryDefinition => SelectedEntry?.Definition ?? "";
    public string OccurrenceLabel => Occurrences.Count == 0
        ? "Tsy misy andininy hita"
        : $"{Occurrences.Count} andininy";

    partial void OnResultsChanged(ObservableCollection<DictionaryEntry> value) =>
        OnPropertyChanged(nameof(HasResults));
    partial void OnStatusChanged(string value) => OnPropertyChanged(nameof(HasStatus));

    partial void OnSelectedEntryChanged(DictionaryEntry? value)
    {
        OnPropertyChanged(nameof(HasSelection));
        OnPropertyChanged(nameof(HasDailyWord));
        OnPropertyChanged(nameof(EntryTitle));
        OnPropertyChanged(nameof(EntryDefinition));

        Occurrences = value is null
            ? new ObservableCollection<DictionaryOccurrence>()
            : new ObservableCollection<DictionaryOccurrence>(_repo.GetOccurrences(value.Id));
        OnPropertyChanged(nameof(HasOccurrences));
        OnPropertyChanged(nameof(OccurrenceLabel));
    }

    public void EnsureLoaded()
    {
        if (_loaded) return;
        _loaded = true;
        DailyWord = _repo.GetDailyWord();
        OnPropertyChanged(nameof(HasDailyWord));
        Results = new ObservableCollection<DictionaryEntry>(_repo.GetAll(120));
        Status = $"{_repo.Count()} fidirana ao amin'ny rakibolana.";
    }

    [RelayCommand]
    private void Search()
    {
        var text = Query.Trim();
        if (text.Length == 0)
        {
            Results = new ObservableCollection<DictionaryEntry>(_repo.GetAll(120));
            SelectedEntry = null;
            Status = $"{_repo.Count()} fidirana ao amin'ny rakibolana.";
            return;
        }

        var results = _repo.Search(text);
        Results = new ObservableCollection<DictionaryEntry>(results);
        SelectedEntry = results.FirstOrDefault();
        Status = results.Count == 0
            ? "Tsy misy fidirana mifanaraka."
            : $"{results.Count} vokatra";
    }

    [RelayCommand]
    private void OpenEntry(DictionaryEntry? entry)
    {
        if (entry is not null) SelectedEntry = entry;
    }

    [RelayCommand]
    private void OpenOccurrence(DictionaryOccurrence? occurrence)
    {
        if (occurrence is not null) _openReference(occurrence.Reference);
    }

    [RelayCommand]
    private void ShowDailyWord()
    {
        if (DailyWord is not null) SelectedEntry = DailyWord;
    }

    [RelayCommand]
    private void NextDailyWord()
    {
        DailyWord = _repo.GetDailyWord(Random.Shared.Next(1, 50));
        OnPropertyChanged(nameof(HasDailyWord));
    }

    [RelayCommand]
    private void Clear()
    {
        Query = "";
        SelectedEntry = null;
        Results = new ObservableCollection<DictionaryEntry>(_repo.GetAll(120));
    }
}
