using System.Collections.Generic;
using System.Linq;
using BaibolyDesktop.Models;
using BaibolyDesktop.Services;
using CommunityToolkit.Mvvm.Input;

namespace BaibolyDesktop.ViewModels;

/// <summary>
/// Bloc Projection (écran secondaire) et bloc Marques (surlignage/favori).
/// </summary>
public partial class MainViewModel
{
    // =====================================================
    // PROJECTION (écran 2)
    // =====================================================

    /// <summary>Envoie le chapitre courant dans le display secondaire.</summary>
    [RelayCommand]
    private void SendToProjection()
    {
        var book = SelectedBook;
        var chapter = SelectedChapter;
        if (book is null || chapter is null || Verses.Count == 0) return;

        var reference = $"{book.ShortName} {chapter.Number}";
        Projection.Show(Verses, reference);
        AddHistory(reference);
    }

    /// <summary>Projette exactement la plage choisie dans l'onglet Baiboly.</summary>
    [RelayCommand]
    private void ProjectSelection()
    {
        var selected = GetSelectionVerses();
        if (selected.Count == 0) return;

        Projection.Show(selected, SelectionReference);
        AddHistory(SelectionReference);
    }

    /// <summary>Projette un seul verset (le texte entier, sans troncature).</summary>
    [RelayCommand]
    private void ShowVerse(Verse? verse)
    {
        if (verse is null || SelectedBook is null || SelectedChapter is null) return;
        Projection.Show(new[] { verse }, ReaderReference);
        AddHistory(VerseReference(verse));
    }

    private void AddHistory(string reading)
    {
        try
        {
            _database.AddHistory(reading, "bible");
            RefreshHistory();
        }
        catch
        {
            // L'historique ne doit jamais bloquer la lecture/projection.
        }
    }

    // Commandes relayées, utilisables au clavier ET depuis le mobile.
    public void HandleRemoteCommand(RemoteCommand cmd)
    {
        switch (cmd.Action)
        {
            case "next": Projection.Next(); break;
            case "previous": Projection.Previous(); break;
            case "blank": Projection.Blank(); break;
            case "select":
                if (cmd.VerseIndex is { } i) Projection.Select(i);
                break;
            case "show":
                OpenReference(cmd.Reference);
                break;
        }
    }

    // =====================================================
    // MARQUES (surlignage + favori) — baiboly_marks.db
    // =====================================================

    public Dictionary<int, VerseMarkState> GetChapterMarks()
    {
        if (SelectedBook is null || SelectedChapter is null) return new();
        try
        {
            return _marks.GetMarksForChapter(SelectedBook.ShortName, SelectedChapter.Number);
        }
        catch
        {
            return new();
        }
    }

    public bool IsFavorite(Verse verse) =>
        GetChapterMarks().TryGetValue(verse.Number, out var mark) && mark.IsFavorite;

    public void ToggleFavorite(Verse verse)
    {
        if (SelectedBook is null || SelectedChapter is null) return;

        _marks.ToggleFavorite(SelectedBook.ShortName, SelectedChapter.Number, verse.Number);
        Status = IsFavorite(verse)
            ? $"Sarobidy : {VerseReference(verse)}"
            : $"Esorina amin'ny sarobidy : {VerseReference(verse)}";
    }

    public void SetHighlight(Verse verse, string? color)
    {
        if (SelectedBook is null || SelectedChapter is null) return;

        _marks.SetHighlight(SelectedBook.ShortName, SelectedChapter.Number, verse.Number, color);
        Status = color is null
            ? $"Voesorina ny marika : {VerseReference(verse)}"
            : $"Voamarika : {VerseReference(verse)}";
    }
}
