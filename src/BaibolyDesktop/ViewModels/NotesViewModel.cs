using System;
using System.Collections.ObjectModel;
using BaibolyDesktop.Data;
using BaibolyDesktop.Models;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace BaibolyDesktop.ViewModels;

/// <summary>
/// Écran « Notes » du PC : portage de NotesActivity. Recherche, filtres par
/// source, notes épinglées d'abord, création libre, édition, copie et
/// suppression. Les données restent dans baiboly_notes.db (même schéma que
/// le mobile).
/// </summary>
public partial class NotesViewModel : ObservableObject
{
    private readonly NoteRepository _repository = new();
    private bool _loaded;

    public ObservableCollection<Note> Notes { get; } = new();

    [ObservableProperty] private string _searchQuery = "";
    [ObservableProperty] private string _sourceFilter = "all";
    [ObservableProperty] private string _status = "";

    public bool HasNotes => Notes.Count > 0;
    public bool IsEmpty => Notes.Count == 0;
    public string CountLabel => Notes.Count switch
    {
        0 => "Tsy misy fanamarihana",
        1 => "1 fanamarihana",
        _ => $"{Notes.Count} fanamarihana"
    };

    // Libellés des puces de filtre, dans l'ordre du mobile.
    public (string Key, string Label)[] Filters { get; } =
    {
        ("all", "Rehetra"),
        (Note.TypeVerse, "Andininy"),
        (Note.TypeSong, "Hira"),
        (Note.TypeProgram, "Fandaharana"),
        (Note.TypeFree, "Malalaka")
    };

    public void EnsureLoaded()
    {
        if (_loaded) return;
        _loaded = true;
        Refresh();
    }

    public void Refresh()
    {
        try
        {
            var notes = _repository.GetAll(SearchQuery, SourceFilter);
            Notes.Clear();
            foreach (var note in notes) Notes.Add(note);

            Status = notes.Count == 0
                ? (SearchQuery.Length > 0
                    ? "Tsy misy vokany hita."
                    : "Tsia, mbola tsy misy fanamarihana. Manomboha amin'ny « Vaovao ».")
                : "";
        }
        catch (Exception ex)
        {
            Status = "Fanamarihana : " + ex.Message;
        }

        OnPropertyChanged(nameof(HasNotes));
        OnPropertyChanged(nameof(IsEmpty));
        OnPropertyChanged(nameof(CountLabel));
    }

    partial void OnSearchQueryChanged(string value) => Refresh();

    [RelayCommand]
    private void SetFilter(string? key)
    {
        SourceFilter = string.IsNullOrWhiteSpace(key) ? "all" : key;
        Refresh();
    }

    [RelayCommand]
    private void TogglePin(Note? note)
    {
        if (note is null) return;
        _repository.SetPinned(note.Id, !note.Pinned);
        Refresh();
    }

    [RelayCommand]
    private void DeleteNote(Note? note)
    {
        if (note is null) return;
        _repository.Delete(note.Id);
        Refresh();
    }

    /// <summary>Notes correspondant à la recherche globale (sans filtrer la liste).</summary>
    public List<Note> Search(string query, int limit = 8)
    {
        if (string.IsNullOrWhiteSpace(query)) return new List<Note>();
        return _repository.GetAll(query, null).Take(limit).ToList();
    }

    /// <summary>Texte brut complet d'une note (copie vers le presse-papiers).</summary>
    public static string PlainTextOf(Note note)
    {
        var text = RichTextCodec.ToPlainText(note.BodyJson);
        return string.IsNullOrWhiteSpace(note.RefLabel)
            ? text
            : note.RefLabel + " — " + text;
    }
}
