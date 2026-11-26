using System;
using System.Collections.ObjectModel;
using System.Linq;
using BaibolyDesktop.Models;
using CommunityToolkit.Mvvm.Input;

namespace BaibolyDesktop.ViewModels;

/// <summary>
/// Bloc Recherche plein texte et bloc IA (explication du passage affiché).
/// </summary>
public partial class MainViewModel
{
    // =====================================================
    // RECHERCHE
    // =====================================================

    [RelayCommand]
    private void Search()
    {
        if (string.IsNullOrWhiteSpace(SearchQuery))
        {
            SearchResults = new ObservableCollection<SearchResult>();
            SearchStatus = "";
            return;
        }

        try
        {
            var results = _database.Search(SearchQuery.Trim());
            SearchResults = new ObservableCollection<SearchResult>(results);
            SearchStatus = results.Count == 0
                ? "Tsy nisy vokatra."
                : $"{results.Count} andininy hita.";
        }
        catch (Exception ex)
        {
            SearchResults = new ObservableCollection<SearchResult>();
            SearchStatus = "Fikarohana : " + ex.Message;
        }
        CurrentPage = 2;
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
