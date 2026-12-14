using System;
using System.Collections.ObjectModel;
using System.Linq;
using BaibolyDesktop.Data;
using BaibolyDesktop.Models;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace BaibolyDesktop.ViewModels;

/// <summary>
/// Écran Fandaharana : programmes de culte, items (vakiteny, hira,
/// fanekena), favoris, réordonnancement et session de lecture.
/// Portage de FandaharanaActivity / ProgramDetailActivity.
/// </summary>
public partial class FandaharanaViewModel : ObservableObject
{
    private readonly FandaharanaRepository _repo = new();
    private readonly WorshipDatabase _worship = new();
    private readonly Action<ProgramItem> _openItem;
    private bool _loaded;

    public FandaharanaViewModel(Action<ProgramItem> openItem)
    {
        _openItem = openItem;
    }

    // =========================================================
    // LISTE DES PROGRAMMES
    // =========================================================

    [ObservableProperty] private ObservableCollection<WorshipProgram> _programs = new();
    [ObservableProperty] private WorshipProgram? _selectedProgram;
    [ObservableProperty] private ObservableCollection<ProgramItem> _items = new();
    [ObservableProperty] private string _newProgramName = "";
    [ObservableProperty] private string _status = "";

    public bool HasPrograms => Programs.Count > 0;
    public bool HasSelection => SelectedProgram is not null;
    public bool HasItems => Items.Count > 0;
    public bool HasStatus => Status.Length > 0;

    public string SelectedTitle => SelectedProgram?.Name ?? "Fandaharana";
    public string SelectedSummary => SelectedProgram?.Summary ?? "";

    partial void OnProgramsChanged(ObservableCollection<WorshipProgram> value) =>
        OnPropertyChanged(nameof(HasPrograms));

    partial void OnItemsChanged(ObservableCollection<ProgramItem> value)
    {
        OnPropertyChanged(nameof(HasItems));
        NotifyItems();
    }

    partial void OnStatusChanged(string value) => OnPropertyChanged(nameof(HasStatus));

    partial void OnSelectedProgramChanged(WorshipProgram? value)
    {
        OnPropertyChanged(nameof(HasSelection));
        OnPropertyChanged(nameof(SelectedTitle));
        OnPropertyChanged(nameof(SelectedSummary));
        if (value is null)
        {
            Items = new ObservableCollection<ProgramItem>();
            return;
        }
        LoadItems(value.Id);
    }

    public void EnsureLoaded()
    {
        if (_loaded) return;
        _loaded = true;
        Refresh();
    }

    [RelayCommand]
    public void Refresh()
    {
        var currentId = SelectedProgram?.Id;
        Programs = new ObservableCollection<WorshipProgram>(_repo.GetAllPrograms());

        SelectedProgram = currentId is not null
            ? Programs.FirstOrDefault(p => p.Id == currentId) ?? Programs.FirstOrDefault()
            : Programs.FirstOrDefault();

        if (SelectedProgram is null) Items = new ObservableCollection<ProgramItem>();
    }

    private void LoadItems(long programId)
    {
        Items = new ObservableCollection<ProgramItem>(_repo.GetItems(programId));
        OnPropertyChanged(nameof(SelectedSummary));
    }

    private void NotifyItems() =>
        OnPropertyChanged(nameof(SelectedSummary));

    [RelayCommand]
    private void CreateProgram()
    {
        var id = _repo.CreateProgram(NewProgramName);
        NewProgramName = "";
        Refresh();
        SelectedProgram = Programs.FirstOrDefault(p => p.Id == id);
        Status = "Vita ny fandaharana vaovao.";
    }

    [RelayCommand]
    private void RenameProgram(string? name)
    {
        if (SelectedProgram is null) return;
        _repo.RenameProgram(SelectedProgram.Id, name ?? SelectedProgram.Name);
        Refresh();
        Status = "Voatahiry ny anarana.";
    }

    [RelayCommand]
    private void DeleteProgram()
    {
        if (SelectedProgram is null) return;
        _repo.DeleteProgram(SelectedProgram.Id);
        Status = "Voafafa ny fandaharana.";
        SelectedProgram = null;
        Refresh();
    }

    [RelayCommand]
    private void DuplicateProgram()
    {
        if (SelectedProgram is null) return;
        var id = _repo.DuplicateProgram(SelectedProgram.Id);
        Refresh();
        SelectedProgram = Programs.FirstOrDefault(p => p.Id == id);
        Status = "Nadika ny fandaharana.";
    }

    // =========================================================
    // AJOUT D'ITEMS
    // =========================================================

    [ObservableProperty] private string _verseReference = "";
    [ObservableProperty] private string _songCategory = "FFPM";
    [ObservableProperty] private int _songNumber;
    [ObservableProperty] private Creed? _creedChoice;
    [ObservableProperty] private ObservableCollection<Creed> _creeds = new();
    [ObservableProperty] private ObservableCollection<string> _songCategories = new();

    public void EnsureChoices()
    {
        if (SongCategories.Count == 0)
            SongCategories = new ObservableCollection<string>(_worship.GetSongCategories());
        if (Creeds.Count == 0)
        {
            var creeds = _worship.GetCreeds();
            Creeds = new ObservableCollection<Creed>(creeds);
            CreedChoice = creeds.FirstOrDefault();
        }
    }

    [RelayCommand]
    private void AddVerse()
    {
        if (SelectedProgram is null) return;
        var reference = VerseReference.Trim();
        if (reference.Length == 0)
        {
            Status = "Ampidiro ny andininy (ohatra : Jao 3:16).";
            return;
        }

        _repo.AddItem(SelectedProgram.Id, "verse", reference, "", null);
        VerseReference = "";
        Status = $"Nampidirina : {reference}";
        LoadItems(SelectedProgram.Id);
        RefreshSummaryInList();
    }

    [RelayCommand]
    private void AddSong()
    {
        if (SelectedProgram is null) return;
        if (SongNumber <= 0 || string.IsNullOrWhiteSpace(SongCategory))
        {
            Status = "Fidio ny sokajy sy ny laharana.";
            return;
        }

        var song = _worship.GetSongs(SongCategory)
            .FirstOrDefault(s => s.Number == SongNumber);
        var title = song?.DisplayTitle ?? "";
        var reference = $"{SongCategory.ToUpperInvariant()} {SongNumber}";
        _repo.AddItem(SelectedProgram.Id, "song", reference, title, null);
        SongNumber = 0;
        Status = $"Nampidirina : {reference}";
        LoadItems(SelectedProgram.Id);
        RefreshSummaryInList();
    }

    [RelayCommand]
    private void AddCreed()
    {
        if (SelectedProgram is null || CreedChoice is null) return;
        _repo.AddItem(SelectedProgram.Id, "fanekena", CreedChoice.Code,
            CreedChoice.DisplayName, null);
        Status = $"Nampidirina : {CreedChoice.DisplayName}";
        LoadItems(SelectedProgram.Id);
        RefreshSummaryInList();
    }

    private void RefreshSummaryInList()
    {
        if (SelectedProgram is null) return;
        SelectedProgram.Items = _repo.GetItems(SelectedProgram.Id);
        OnPropertyChanged(nameof(SelectedSummary));
    }

    // =========================================================
    // ACTIONS SUR LES ITEMS
    // =========================================================

    [RelayCommand]
    private void OpenItem(ProgramItem? item)
    {
        if (item is not null) _openItem(item);
    }

    [RelayCommand]
    private void ToggleFavorite(ProgramItem? item)
    {
        if (item is null) return;
        item.Favorite = !item.Favorite;
        _repo.SetFavorite(item.Id, item.Favorite);
        if (SelectedProgram is not null) LoadItems(SelectedProgram.Id);
    }

    [RelayCommand]
    private void RemoveItem(ProgramItem? item)
    {
        if (item is null) return;
        _repo.RemoveItem(item.Id);
        if (SelectedProgram is not null) LoadItems(SelectedProgram.Id);
        Status = "Voafafa ny singa.";
    }

    [RelayCommand]
    private void MoveUp(ProgramItem? item)
    {
        if (item is null) return;
        var index = Items.IndexOf(item);
        if (index <= 0) return;
        var ids = Items.Select(i => i.Id).ToList();
        (ids[index - 1], ids[index]) = (ids[index], ids[index - 1]);
        if (SelectedProgram is not null) _repo.Reorder(SelectedProgram.Id, ids);
        if (SelectedProgram is not null) LoadItems(SelectedProgram.Id);
    }

    [RelayCommand]
    private void MoveDown(ProgramItem? item)
    {
        if (item is null) return;
        var index = Items.IndexOf(item);
        if (index < 0 || index >= Items.Count - 1) return;
        var ids = Items.Select(i => i.Id).ToList();
        (ids[index + 1], ids[index]) = (ids[index], ids[index + 1]);
        if (SelectedProgram is not null) _repo.Reorder(SelectedProgram.Id, ids);
        if (SelectedProgram is not null) LoadItems(SelectedProgram.Id);
    }

    public void SaveItemDetails(ProgramItem item)
    {
        _repo.UpdateItem(item);
        if (SelectedProgram is not null) LoadItems(SelectedProgram.Id);
        Status = "Voatahiry ny singa.";
    }

    /// <summary>Crée une copie de l'item juste après l'original.</summary>
    [RelayCommand]
    private void DuplicateItem(ProgramItem? item)
    {
        if (item is null || SelectedProgram is null) return;
        var newId = _repo.AddItem(SelectedProgram.Id, item.Type, item.Reference,
            item.Title, item.Description);
        if (item.Favorite) _repo.SetFavorite(newId, true);

        var ids = Items.Select(i => i.Id).ToList();
        var index = Items.IndexOf(item);
        if (index >= 0)
        {
            ids.Remove(newId);
            ids.Insert(Math.Min(index + 1, ids.Count), newId);
            _repo.Reorder(SelectedProgram.Id, ids);
        }
        LoadItems(SelectedProgram.Id);
        Status = "Nadika ny singa.";
    }

    // =========================================================
    // SESSION DE LECTURE
    // =========================================================

    [ObservableProperty] private bool _isSession;
    [ObservableProperty] private int _sessionIndex = -1;
    [ObservableProperty] private ProgramItem? _sessionItem;

    /// <summary>Joue le hira et passe au suivant quand il se termine.</summary>
    [ObservableProperty] private bool _autoAdvance = true;

    /// <summary>Demande l'ouverture audio d'un hira (référence « FFPM 49 »…).</summary>
    public event Action<string>? SongRequested;

    public bool HasSessionItem => SessionItem is not null;
    public string SessionCounter => Items.Count == 0
        ? ""
        : $"{SessionIndex + 1} / {Items.Count}";

    partial void OnIsSessionChanged(bool value)
    {
        if (value) StartAt(0);
        else
        {
            SessionItem = null;
            SessionIndex = -1;
        }
    }

    partial void OnSessionItemChanged(ProgramItem? value) =>
        OnPropertyChanged(nameof(HasSessionItem));

    partial void OnAutoAdvanceChanged(bool value)
    {
        if (value && IsSession) RequestSong(SessionItem);
    }

    partial void OnSessionIndexChanged(int value) =>
        OnPropertyChanged(nameof(SessionCounter));

    [RelayCommand]
    private void StartSession()
    {
        if (Items.Count == 0) return;
        IsSession = true;
    }

    [RelayCommand]
    private void EndSession()
    {
        IsSession = false;
        SessionEnded?.Invoke();
    }

    /// <summary>La session est fermée : l'audio doit s'arrêter.</summary>
    public event Action? SessionEnded;

    private void StartAt(int index)
    {
        if (Items.Count == 0) return;
        SessionIndex = Math.Clamp(index, 0, Items.Count - 1);
        SessionItem = Items[SessionIndex];
        OnPropertyChanged(nameof(SessionCounter));

        RequestSong(SessionItem);
    }

    private void RequestSong(ProgramItem? item)
    {
        if (!AutoAdvance || item is null || item.Type != "song") return;
        if (string.IsNullOrWhiteSpace(item.Reference)) return;
        SongRequested?.Invoke(item.Reference.Trim());
    }

    /// <summary>
    /// Le morceau en cours est terminé : avance au prochain item qui a
    /// quelque chose à jouer (session de programme).
    /// </summary>
    public void NotifyPlaybackEnded()
    {
        if (!IsSession || !AutoAdvance) return;
        if (SessionIndex < 0 || SessionIndex >= Items.Count - 1) return;
        StartAt(SessionIndex + 1);
    }

    [RelayCommand]
    private void SessionNext()
    {
        if (Items.Count == 0) return;
        StartAt(Math.Min(Items.Count - 1, SessionIndex + 1));
    }

    [RelayCommand]
    private void SessionPrevious()
    {
        if (Items.Count == 0) return;
        StartAt(Math.Max(0, SessionIndex - 1));
    }

    [RelayCommand]
    private void SessionOpen()
    {
        if (SessionItem is not null) _openItem(SessionItem);
    }
}
