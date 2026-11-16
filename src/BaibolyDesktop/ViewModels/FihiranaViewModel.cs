using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Text;
using BaibolyDesktop.Data;
using BaibolyDesktop.Models;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace BaibolyDesktop.ViewModels;

/// <summary>
/// Portage de FihiranaFragment / SongListActivity / SongDetailActivity :
/// catégories, saisie du numéro, liste avec recherche, puis le hira
/// lui-même (couplets + refrain). La lecture audio (PlaybackService) et le
/// solfège restent à porter.
/// </summary>
public partial class FihiranaViewModel : ObservableObject
{
    private readonly WorshipDatabase _db = new();
    private List<Song> _allSongs = new();
    private bool _loaded;

    [ObservableProperty] private ObservableCollection<string> _categories = new();
    [ObservableProperty] private string _selectedCategory = "";
    [ObservableProperty] private ObservableCollection<Song> _songs = new();
    [ObservableProperty] private string _searchQuery = "";
    [ObservableProperty] private string _numberQuery = "";
    [ObservableProperty] private string _status = "";

    [ObservableProperty] private Song? _selectedSong;
    [ObservableProperty] private ObservableCollection<SongVerse> _verses = new();
    [ObservableProperty] private string _authors = "";
    [ObservableProperty] private int _songIndex = -1;

    public bool IsList => SelectedSong is null;
    public bool IsSong => SelectedSong is not null;
    public bool HasSongs => Songs.Count > 0;
    public bool HasStatus => Status.Length > 0;
    public bool HasAuthors => Authors.Length > 0;

    public string SongTitle => SelectedSong is null
        ? ""
        : $"{SelectedSong.Category.ToUpperInvariant()} {SelectedSong.Number}";

    /// <summary>Titre + couplets, même format que le copier mobile.</summary>
    public string ColumnTitle => SongTitle;

    partial void OnSelectedSongChanged(Song? value)
    {
        OnPropertyChanged(nameof(IsList));
        OnPropertyChanged(nameof(IsSong));
        OnPropertyChanged(nameof(SongTitle));
    }

    partial void OnSongsChanged(ObservableCollection<Song> value) =>
        OnPropertyChanged(nameof(HasSongs));

    partial void OnStatusChanged(string value) => OnPropertyChanged(nameof(HasStatus));
    partial void OnAuthorsChanged(string value) => OnPropertyChanged(nameof(HasAuthors));

    /// <summary>Chargement paresseux à la première ouverture de l'onglet.</summary>
    public void EnsureLoaded()
    {
        if (_loaded) return;
        _loaded = true;

        Categories = new ObservableCollection<string>(_db.GetSongCategories());
        SelectedCategory = Categories.Contains("FFPM")
            ? "FFPM"
            : Categories.FirstOrDefault() ?? "";
        LoadCategory(SelectedCategory);
    }

    private void LoadCategory(string category)
    {
        _allSongs = _db.GetSongs(category);
        Songs = new ObservableCollection<Song>(_allSongs);
        SearchQuery = "";
        NumberQuery = "";
        Status = _allSongs.Count == 0
            ? "Tsy misy hira amin'ity sokajy ity."
            : $"{_allSongs.Count} hira";
    }

    [RelayCommand]
    private void SelectCategory(string? category)
    {
        if (string.IsNullOrWhiteSpace(category)) return;
        SelectedCategory = category;
        LoadCategory(category);
    }

    [RelayCommand]
    private void Search()
    {
        var query = SearchQuery.Trim();
        if (query.Length == 0)
        {
            Songs = new ObservableCollection<Song>(_allSongs);
            Status = $"{_allSongs.Count} hira";
            return;
        }

        // Moins de 2 caractères : filtrage local sur le numéro et le titre.
        if (query.Length < 2)
        {
            var lower = query.ToLowerInvariant();
            var filtered = _allSongs
                .Where(s => s.Number.ToString().Contains(lower)
                            || (s.Title ?? "").ToLowerInvariant().Contains(lower))
                .ToList();
            Songs = new ObservableCollection<Song>(filtered);
            Status = filtered.Count == 0 ? "Tsy misy vokany hita" : $"{filtered.Count} hira";
            return;
        }

        var results = _db.SearchSongs(query, SelectedCategory);
        if (results.Count == 0)
        {
            var lower = query.ToLowerInvariant();
            results = _allSongs
                .Where(s => s.Number.ToString().Contains(lower)
                            || (s.Title ?? "").ToLowerInvariant().Contains(lower))
                .ToList();
        }

        Songs = new ObservableCollection<Song>(results);
        Status = results.Count == 0 ? "Tsy misy vokany hita" : $"{results.Count} hira";
    }

    // ---------------------------------------------------------------
    // PAVNUM (parité avec FihiranaFragment.setupNumPad)
    // Mêmes règles : pas de 0 en tête, nombre de chiffres limité par le
    // plus grand numéro de la catégorie, refus au-delà du total.
    // ---------------------------------------------------------------

    [RelayCommand]
    private void PressDigit(string? digit)
    {
        if (string.IsNullOrEmpty(digit) || digit.Length != 1 || !char.IsAsciiDigit(digit[0]))
            return;

        if (_allSongs.Count == 0)
        {
            Status = "Tsy misy hira amin'ity sokajy ity.";
            return;
        }

        if (NumberQuery.Length == 0 && digit == "0")
        {
            Status = "Tsy manomboka amin'ny 0 ny laharana.";
            return;
        }

        var maxChars = _allSongs.Count.ToString().Length;
        if (NumberQuery.Length >= maxChars)
        {
            Status = "Laharana feno.";
            return;
        }

        var next = NumberQuery + digit;
        if (int.TryParse(next, out var value) && value > _allSongs.Count)
        {
            Status = $"Tsy misy hira {next} (hatramin'ny {_allSongs.Count}).";
            return;
        }

        NumberQuery = next;
        Status = $"Hira {next} / {_allSongs.Count}";
    }

    [RelayCommand]
    private void Backspace()
    {
        if (NumberQuery.Length == 0) return;
        NumberQuery = NumberQuery[..^1];
        Status = NumberQuery.Length == 0
            ? $"{_allSongs.Count} hira"
            : $"Hira {NumberQuery} / {_allSongs.Count}";
    }

    [RelayCommand]
    private void ClearNumber()
    {
        NumberQuery = "";
        Status = $"{_allSongs.Count} hira";
    }

    [RelayCommand]
    private void OpenNumber()
    {
        if (!int.TryParse(NumberQuery.Trim(), out var number))
        {
            Status = "Ampidiro ny laharana.";
            return;
        }

        var song = _allSongs.FirstOrDefault(s => s.Number == number);
        if (song is null)
        {
            Status = $"Tsy hita ny hira {number}.";
            return;
        }

        OpenSong(song);
        NumberQuery = "";
    }

    [RelayCommand]
    private void OpenSong(Song? song)
    {
        if (song is null) return;

        try
        {
            SelectedSong = song;
            Verses = new ObservableCollection<SongVerse>(_db.GetSongVerses(song.Id));
            Authors = string.Join(", ", _db.GetSongAuthors(song.Id));
            SongIndex = _allSongs.FindIndex(s => s.Id == song.Id);
            Status = "";
        }
        catch (Exception ex)
        {
            Status = "Fihirana : " + ex.Message;
        }
    }

    [RelayCommand]
    private void CloseSong()
    {
        SelectedSong = null;
        Verses = new ObservableCollection<SongVerse>();
        Authors = "";
        SongIndex = -1;
    }

    [RelayCommand]
    private void Next()
    {
        if (_allSongs.Count == 0) return;
        var index = SongIndex < 0 ? 0 : Math.Min(_allSongs.Count - 1, SongIndex + 1);
        OpenSong(_allSongs[index]);
    }

    [RelayCommand]
    private void Previous()
    {
        if (_allSongs.Count == 0) return;
        var index = SongIndex < 0 ? 0 : Math.Max(0, SongIndex - 1);
        OpenSong(_allSongs[index]);
    }

    /// <summary>"FFPM 49" + couplets, pour le presse-papiers.</summary>
    public string BuildClipboardText()
    {
        if (SelectedSong is null) return "";

        var builder = new StringBuilder(SongTitle);
        foreach (var verse in Verses)
        {
            builder.AppendLine();
            builder.AppendLine();
            if (verse.Label.Length > 0) builder.Append(verse.Label).Append(' ');
            builder.Append(verse.Text.Trim());
        }
        return builder.ToString();
    }
}
