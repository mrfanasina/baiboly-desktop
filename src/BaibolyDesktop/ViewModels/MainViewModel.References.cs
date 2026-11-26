using System;
using System.Collections.ObjectModel;
using System.Linq;
using BaibolyDesktop.Data;
using BaibolyDesktop.Models;
using CommunityToolkit.Mvvm.Input;

namespace BaibolyDesktop.ViewModels;

/// <summary>
/// Bloc Références : le détecteur unique partagé par l'accueil, la recherche,
/// le mofonaina et les commandes distantes. Une référence complète s'ouvre
/// directement dans le lecteur, sans passer par les grilles de choix.
/// </summary>
public partial class MainViewModel
{
    /// <summary>Ouvre une référence ("Gen 2:4-9", "Sal 111") dans le lecteur.</summary>
    [RelayCommand]
    private void OpenReference(string? reference)
    {
        if (string.IsNullOrWhiteSpace(reference)) return;

        // Le parseur partagé avec le mobile gère aussi "2 Petera 3,1 - 10",
        // "Sal.117" ou les listes de versets ("Lio 2:39b,42,44").
        var parsed = BibleRefParser.Parse(reference);
        if (parsed is null)
        {
            Status = $"Tsy fantatra ny andininy : {reference}";
            return;
        }
        OpenParsedReference(parsed);
    }

    /// <summary>
    /// Ouvre une référence déjà complète (
    /// "Lev 5:1-6", "Sal 1", "Lio 2:39b,42,44") DIRECTEMENT dans le lecteur.
    /// Le choix toko → andininy ne sert que dans l'onglet Baiboly, quand on
    /// désigne un livre ; ailleurs on affiche tout de suite le passage.
    /// "Sal 1" reste le Salamo 1 entier (EndVerse = 999 côté parseur).
    /// </summary>
    private void OpenParsedReference(BibleRefParser.ParsedRef parsed)
    {
        try
        {
            var resolved = _database.ResolveParsedReference(parsed);
            var reference = resolved.Reference;

            if (resolved.Verses.Count == 0)
            {
                Status = $"Tsy hita ny andininy : {reference}";
                return;
            }

            var book = Books.FirstOrDefault(b => b.Id == resolved.BookId)
                       ?? _database.FindBook(resolved.BookId);
            if (book is null)
            {
                Status = $"Tsy hita ny boky : {reference}";
                return;
            }

            // On garde le contexte du livre/toko pour la projection et les
            // marques, mais on n'affiche jamais les grilles de choix.
            if (SelectedBook?.Id != book.Id) SelectedBook = book;
            var chapter = Chapters.FirstOrDefault(c => c.Number == resolved.Chapter);
            if (chapter is not null && SelectedChapter?.Number != chapter.Number)
                SelectedChapter = chapter;

            // On reste sur la page d'origine (accueil, recherche, mofonaina).
            // En fermant le lecteur, l'utilisateur retrouve donc son écran,
            // et non l'onglet Baiboly resté sur le choix du chapitre.
            _readerOpenedDirect = true;
            IsBookPicker = false;
            ReadingVerses = new ObservableCollection<Verse>(resolved.Verses);
            ReadingReference = reference;
            OpenFullscreen();

            Projection.Show(resolved.Verses, reference);
            AddHistory(reference);
        }
        catch (Exception ex)
        {
            Status = $"{parsed.Display} : {ex.Message}";
        }
    }

    /// <summary>
    /// Détecteur central utilisé partout (mofonaina, accueil, recherche…) :
    /// une référence biblique ou un libellé de hira ouvre directement la
    /// bonne page, comme le parseur unique du mobile. Tout ce qui n'est ni
    /// l'un ni l'autre (Vavaka, Mofonaina…) reste sur la page Mofonaina.
    /// </summary>
    [RelayCommand]
    private void OpenAny(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return;

        // 1) Hira ou référence biblique complète : ouverture directe.
        if (TryOpenDetected(text)) return;

        // 2) Étapes de liturgie non bibliques : on ouvre le mofonaina.
        GoMofonaina();
    }

    /// <summary>
    /// Détecteur unique utilisé par les champs de recherche, l'accueil, le
    /// mofonaina et la recherche : un libellé de hira ou une référence
    /// biblique complète s'ouvre directement, sans étape de choix.
    /// "Sal 1" est compris comme le Salamo 1 entier.
    /// </summary>
    public bool TryOpenDetected(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return false;

        // 1) Hira ("FFPM 790", "Hira 140: 1", "Antema 5"…).
        if (Fihirana.TryOpenLabel(text))
        {
            CurrentPage = 4;
            return true;
        }

        // 2) Référence biblique, même sans verset : "Sal 1" = Salamo 1 entier.
        var parsed = BibleRefParser.Parse(text);
        if (parsed is not null)
        {
            OpenParsedReference(parsed);
            return true;
        }

        return false;
    }

    /// <summary>Entrée de recherche : ouvre la référence/le hira, sinon cherche.</summary>
    [RelayCommand]
    private void OpenDetectedOrSearch()
    {
        if (!TryOpenDetected(SearchQuery.Trim())) Search();
    }

    /// <summary>Ouvre un hira précis (catégorie + numéro) depuis le mofonaina.</summary>
    private void OpenSong(string category, int number)
    {
        if (Fihirana.OpenByNumber(category, number))
            CurrentPage = 4;
        else
            Status = $"Tsy hita ny hira {category.ToUpperInvariant()} {number}";
    }

    [RelayCommand] private void OpenDailyReading() => OpenReference(DailyReference);
}
