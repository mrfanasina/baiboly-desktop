using System.Collections.Generic;
using System.Linq;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using BaibolyDesktop.Models;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace BaibolyDesktop.ViewModels;

/// <summary>
/// Le "cortex" de la projection : état unique du texte affiché sur l'écran 2.
/// Toutes les sources de commande écrivent ici :
///   - la fenêtre contrôle (boutons, clavier)
///   - le mobile via RemoteControlServer
///   - la fenêtre foulure future (télécommande, présentateur…)
/// </summary>
public partial class ProjectionViewModel : ObservableObject
{
    private List<Verse> _verses = new();
    private int _verseIndex = -1;
    private string _referenceBase = "";

    [ObservableProperty]
    private string _reference = "Baiboly";

    [ObservableProperty]
    private string _text = "";

    [ObservableProperty]
    private string _verseTitle = "";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(BackgroundBrush))]
    private string _background = "#FFFFFF";

    /// <summary>Fond, converti en brush pour le XAML.</summary>
    public IBrush BackgroundBrush
    {
        get
        {
            try { return new ImmutableSolidColorBrush(Color.Parse(Background)); }
            catch { return Brushes.White; }
        }
    }

    /// <summary>Affiche une lecture à partir du premier verset.</summary>
    public void Show(IEnumerable<Verse> verses, string reference, string? background = null)
    {
        _verses = verses.ToList();
        _verseIndex = _verses.Count > 0 ? 0 : -1;
        _referenceBase = reference;
        if (background is not null) Background = background;
        ApplyCurrent();
    }

    /// <summary>Verset suivant : on projette le texte entier du verset.</summary>
    [RelayCommand]
    public void Next()
    {
        if (_verseIndex < _verses.Count - 1)
        {
            _verseIndex++;
            ApplyCurrent();
        }
    }

    [RelayCommand]
    public void Previous()
    {
        if (_verseIndex > 0)
        {
            _verseIndex--;
            ApplyCurrent();
        }
    }

    /// <summary>Verset n (0-based) reçu du mobile.</summary>
    public void Select(int verseIndex)
    {
        if (verseIndex >= 0 && verseIndex < _verses.Count)
        {
            _verseIndex = verseIndex;
            ApplyCurrent();
        }
    }

    /// <summary>Éteint l'affichage, sans perdre la position.</summary>
    [RelayCommand]
    public void Blank()
    {
        Text = "";
        VerseTitle = "";
        Reference = "";
    }

    private void ApplyCurrent()
    {
        if (_verseIndex < 0 || _verseIndex >= _verses.Count)
        {
            Blank();
            return;
        }
        var verse = _verses[_verseIndex];
        Text = verse.Text.Trim();
        VerseTitle = verse.Title ?? "";
        Reference = string.IsNullOrEmpty(_referenceBase)
            ? ""
            : $"{_referenceBase}:{verse.Number}";
    }
}
