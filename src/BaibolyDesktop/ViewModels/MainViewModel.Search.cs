using System;
using System.Collections.ObjectModel;
using System.Linq;
using BaibolyDesktop.Data;
using BaibolyDesktop.Models;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace BaibolyDesktop.ViewModels;

/// <summary>
/// Bloc Recherche plein texte et bloc IA (explication du passage affiché).
/// </summary>
public partial class MainViewModel
{
    // =====================================================
    // RECHERCHE GLOBALE (versets + hira + fanekena + notes)
    // =====================================================

    [ObservableProperty] private ObservableCollection<Song> _songResults = new();
    [ObservableProperty] private ObservableCollection<Creed> _creedResults = new();
    [ObservableProperty] private ObservableCollection<Note> _noteResults = new();
    [ObservableProperty] private ObservableCollection<DictionaryEntry> _dictionaryResults = new();

    public bool HasSearchResults => SearchResults.Count > 0;
    public bool HasSongResults => SongResults.Count > 0;
    public bool HasCreedResults => CreedResults.Count > 0;
    public bool HasNoteResults => NoteResults.Count > 0;
    public bool HasDictionaryResults => DictionaryResults.Count > 0;

    partial void OnSearchResultsChanged(ObservableCollection<SearchResult> value) =>
        OnPropertyChanged(nameof(HasSearchResults));
    partial void OnSongResultsChanged(ObservableCollection<Song> value) =>
        OnPropertyChanged(nameof(HasSongResults));
    partial void OnCreedResultsChanged(ObservableCollection<Creed> value) =>
        OnPropertyChanged(nameof(HasCreedResults));
    partial void OnNoteResultsChanged(ObservableCollection<Note> value) =>
        OnPropertyChanged(nameof(HasNoteResults));
    partial void OnDictionaryResultsChanged(ObservableCollection<DictionaryEntry> value) =>
        OnPropertyChanged(nameof(HasDictionaryResults));

    [RelayCommand]
    private void Search()
    {
        if (string.IsNullOrWhiteSpace(SearchQuery))
        {
            ClearSearchResults();
            SearchStatus = "";
            return;
        }

        var query = SearchQuery.Trim();
        try
        {
            var verses = _database.Search(query);
            SearchResults = new ObservableCollection<SearchResult>(verses);
            SongResults = new ObservableCollection<Song>(_worship.SearchAllSongs(query));
            CreedResults = new ObservableCollection<Creed>(_worship.SearchCreeds(query));

            NotesPage.EnsureLoaded();
            NoteResults = new ObservableCollection<Note>(NotesPage.Search(query));

            // Dictionnaire biblique (comme GlobalSearchService côté mobile) :
            // les fiches correspondantes apparaissent avant les versets.
            var dictRepo = new DictionaryRepository();
            DictionaryResults = new ObservableCollection<DictionaryEntry>(dictRepo.Search(query, 8));

            var total = verses.Count + SongResults.Count + CreedResults.Count + NoteResults.Count + DictionaryResults.Count;
            SearchStatus = total == 0
                ? "Tsy nisy vokatra."
                : $"{DictionaryResults.Count} rakibolana, {verses.Count} andininy, {SongResults.Count} hira, "
                  + $"{CreedResults.Count} fanekena, {NoteResults.Count} fanamarihana.";
        }
        catch (Exception ex)
        {
            ClearSearchResults();
            SearchStatus = "Fikarohana : " + ex.Message;
        }
        CurrentPage = 2;
    }

    private void ClearSearchResults()
    {
        SearchResults = new ObservableCollection<SearchResult>();
        SongResults = new ObservableCollection<Song>();
        CreedResults = new ObservableCollection<Creed>();
        NoteResults = new ObservableCollection<Note>();
        DictionaryResults = new ObservableCollection<DictionaryEntry>();
    }

    [RelayCommand]
    private void OpenSearchSong(Song? song)
    {
        if (song is null) return;
        if (Fihirana.OpenByNumber(song.Category, song.Number)) CurrentPage = 4;
        else Status = $"Tsy hita ny hira {song.Category} {song.Number}";
    }

    [RelayCommand]
    private void OpenSearchCreed(Creed? creed)
    {
        if (creed is null) return;
        Fanekena.EnsureLoaded();
        Fanekena.Selected = creed;
        CurrentPage = 5;
    }

    [RelayCommand]
    private void OpenSearchNote(Note? note)
    {
        if (note is null) return;
        NotesPage.EnsureLoaded();
        OpenNoteRequested?.Invoke(note);
    }

    [RelayCommand]
    private void OpenSearchDictionary(DictionaryEntry? entry)
    {
        if (entry is null) return;
        DictionaryPage.EnsureLoaded();
        DictionaryPage.SelectedEntry = entry;
        CurrentPage = 12;
    }

    // =====================================================
    // IA (miroir de AiExplanationActivity, version resserée)
    // =====================================================

    /// <summary>Explique le toko affiché dans la fenêtre de discussion.</summary>
    [RelayCommand]
    private void Explain()
    {
        if (Verses.Count == 0) return;
        var passage = string.Join(" ", Verses.Select(v => v.Text.Trim()));
        OpenAiChat($"Voici un passage biblique ({ReaderReference}) :\n\"{passage}\". " +
                   "Donne une explication de ce passage en suivant les consignes de style, " +
                   "niveau, langue et longueur de tes instructions.");
    }

    /// <summary>Explique un seul verset (menu contextuel du lecteur).</summary>
    public void ExplainVerse(Verse verse) =>
        OpenAiChat($"Voici un passage biblique ({VerseReference(verse)}) :\n\"{verse.Text.Trim()}\". " +
                   "Donne une explication de ce passage en suivant les consignes de style, " +
                   "niveau, langue et longueur de tes instructions.");
}
