using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using BaibolyDesktop.Models;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace BaibolyDesktop.ViewModels;

/// <summary>
/// Bloc Baiboly : choix du livre, du toko et de la plage d'andininy,
/// lecture dans le lecteur, plein écran et navigation de chapitre.
/// C'est le seul endroit où l'on choisit un chapitre ; les références
/// complètes ouvertes ailleurs passent directement au lecteur.
/// </summary>
public partial class MainViewModel
{
    // =====================================================
    // LIVRE / TOKO / ANDININY
    // =====================================================

    partial void OnSelectedBookChanged(Book? value)
    {
        OnPropertyChanged(nameof(ReaderReference));
        if (value is null) return;

        // Un livre change : on recharge ses toko et on sélectionne le premier.
        Chapters = new ObservableCollection<Chapter>(_database.GetChapters(value.Id));
        if (Chapters.Count > 0) SelectedChapter = Chapters[0];
        IsBookPicker = false;
    }

    partial void OnBooksChanged(ObservableCollection<Book> value)
    {
        OldTestamentBooks.Clear();
        NewTestamentBooks.Clear();
        foreach (var book in value)
            (book.IsOldTestament ? OldTestamentBooks : NewTestamentBooks).Add(book);
    }

    partial void OnSelectedChapterChanged(Chapter? value)
    {
        OnPropertyChanged(nameof(ReaderReference));
        OnPropertyChanged(nameof(SelectionReference));
        OnPropertyChanged(nameof(CanGoPreviousChapter));
        OnPropertyChanged(nameof(CanGoNextChapter));
        if (value is null) return;

        // Les andininy du toko sont la source des deux listes de la vue.
        Verses = new ObservableCollection<Verse>(_database.GetVerses(value.BookId, value.Number));
    }

    partial void OnVersesChanged(ObservableCollection<Verse> value)
    {
        OnPropertyChanged(nameof(HasVerses));
        OnPropertyChanged(nameof(ReaderReference));
        OnPropertyChanged(nameof(SelectionReference));

        var numbers = value.Select(v => v.Number).ToList();
        VerseNumbers = new ObservableCollection<int>(numbers);

        // Par défaut on propose le toko entier : l'utilisateur peut ensuite
        // resserrer la plage avec les deux listes de la vue.
        StartVerse = numbers.Count > 0 ? numbers[0] : 0;
        EndVerse = numbers.Count > 0 ? numbers[^1] : 0;
        EndVerseNumbers = new ObservableCollection<int>(numbers);
        RefreshSelectionPreview();
    }

    partial void OnStartVerseChanged(int value)
    {
        var first = VerseNumbers.Count > 0 ? VerseNumbers[0] : 0;
        var last = VerseNumbers.Count > 0 ? VerseNumbers[^1] : 0;
        var start = value <= 0 ? first : value;

        // La liste de fin ne propose que les andininy après le début.
        EndVerseNumbers = new ObservableCollection<int>(
            VerseNumbers.Where(number => number >= start));

        if (EndVerse < start || EndVerse > last)
            EndVerse = start > 0 ? start : last;

        OnPropertyChanged(nameof(SelectionReference));
        RefreshSelectionPreview();
    }

    partial void OnEndVerseChanged(int value)
    {
        OnPropertyChanged(nameof(SelectionReference));
        RefreshSelectionPreview();
    }

    /// <summary>Petit extrait du passage sélectionné, pour l'aperçu.</summary>
    private void RefreshSelectionPreview()
    {
        var selected = Verses
            .Where(v => v.Number >= StartVerse && v.Number <= EndVerse)
            .Select(v => v.Text.Trim())
            .Where(text => text.Length > 0)
            .ToList();

        if (selected.Count == 0)
        {
            SelectionPreview = "";
            return;
        }

        var text = string.Join(" ", selected);
        SelectionPreview = text.Length > 700
            ? text[..700].TrimEnd() + "..."
            : text;
    }

    [RelayCommand]
    private void IncreaseReadingFont() =>
        FullscreenFontSize = Math.Min(150, FullscreenFontSize + 4);

    [RelayCommand]
    private void DecreaseReadingFont() =>
        FullscreenFontSize = Math.Max(18, FullscreenFontSize - 4);

    /// <summary>Plein écran : première ouverture un peu plus grande que le lecteur.</summary>
    private void OpenFullscreen()
    {
        if (!_fullscreenFontSeeded)
        {
            _fullscreenFontSeeded = true;
            FullscreenFontSize = Math.Clamp(ReaderFontSize + 12, 18, 150);
        }
        IsReaderFullscreen = true;
    }

    /// <summary>Sélection courante, bornée aux andininy du toko.</summary>
    private List<Verse> GetSelectionVerses()
    {
        if (SelectedChapter is null || Verses.Count == 0) return new();

        var first = Verses[0].Number;
        var last = Verses[^1].Number;
        var start = StartVerse <= 0 ? first : Math.Clamp(StartVerse, first, last);
        var end = EndVerse <= 0 ? last : Math.Clamp(EndVerse, start, last);

        return Verses
            .Where(v => v.Number >= start && v.Number <= end)
            .ToList();
    }

    /// <summary>Lit la plage choisie dans le lecteur plein écran.</summary>
    [RelayCommand]
    private void ReadSelection()
    {
        var selected = GetSelectionVerses();
        if (selected.Count == 0) return;

        ReadingVerses = new ObservableCollection<Verse>(selected);
        ReadingReference = SelectionReference;
        _readerOpenedDirect = false;
        OpenFullscreen();
        AddHistory(ReadingReference);
    }

    /// <summary>Ferme le lecteur et rend la main à l'écran d'où l'on vient.</summary>
    [RelayCommand]
    private void CloseFullscreen()
    {
        // Après une référence directe ouverte depuis l'onglet Baiboly, on
        // revient au choix des livres, pas à une grille de chapitres vide.
        if (_readerOpenedDirect && CurrentPage == 1)
            IsBookPicker = true;

        _readerOpenedDirect = false;
        IsReaderFullscreen = false;
    }

    public bool CanGoPreviousChapter => SelectedChapter is not null &&
        Chapters.IndexOf(SelectedChapter) > 0;

    public bool CanGoNextChapter => SelectedChapter is not null &&
        Chapters.IndexOf(SelectedChapter) < Chapters.Count - 1;

    partial void OnChaptersChanged(ObservableCollection<Chapter> value)
    {
        OnPropertyChanged(nameof(CanGoPreviousChapter));
        OnPropertyChanged(nameof(CanGoNextChapter));
    }

    /// <summary>Chapitre suivant, lu en entier (navigation de lecture PC).</summary>
    [RelayCommand]
    private void NextReadingChapter()
    {
        if (SelectedChapter is null) return;
        var index = Chapters.IndexOf(SelectedChapter);
        if (index < 0 || index + 1 >= Chapters.Count) return;
        OpenChapter(Chapters[index + 1]);
    }

    [RelayCommand]
    private void PreviousReadingChapter()
    {
        if (SelectedChapter is null) return;
        var index = Chapters.IndexOf(SelectedChapter);
        if (index <= 0) return;
        OpenChapter(Chapters[index - 1]);
    }

    /// <summary>Ouvre un toko entier dans le lecteur plein écran.</summary>
    private void OpenChapter(Chapter chapter)
    {
        SelectedChapter = chapter;
        if (Verses.Count == 0) return;

        IsBookPicker = false;
        ReadingVerses = new ObservableCollection<Verse>(Verses);
        ReadingReference = ReaderReference;
        _readerOpenedDirect = false;
        OpenFullscreen();
        AddHistory(ReadingReference);
    }
}
