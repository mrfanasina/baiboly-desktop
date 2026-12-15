using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using Avalonia.Threading;
using BaibolyDesktop.Data;
using BaibolyDesktop.Models;
using BaibolyDesktop.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace BaibolyDesktop.ViewModels;

/// <summary>
/// Portage de FihiranaFragment / SongListActivity / SongDetailActivity :
/// catégories, saisie du numéro, liste avec recherche, puis le hira
/// lui-même (couplets + refrain), avec ouverture de sa partition solfa dans
/// une fenêtre séparée. La lecture audio (PlaybackService) reste à porter.
/// </summary>
public partial class FihiranaViewModel : ObservableObject
{
    private readonly WorshipDatabase _db = new();
    private readonly PlaybackRepository _playbackRepo = new();
    private readonly AudioPlayer _player = new();
    private List<Song> _allSongs = new();
    private bool _loaded;

    public FihiranaViewModel()
    {
        _player.StateChanged += () => Dispatcher.UIThread.Post(() =>
        {
            IsPlaying = _player.IsPlaying;
            PlayerStatus = _player.Status;
            if (!_player.IsPlaying) PlayingLabel = "";
        });

        _player.PlaybackEnded += () => Dispatcher.UIThread.Post(() => PlaybackEnded?.Invoke());
    }

    /// <summary>Un morceau s'est terminé seul (utilisé par la session de programme).</summary>
    public event Action? PlaybackEnded;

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

    // ===== Solfa (partition importée dans song_solfa) =====
    [ObservableProperty] private SolfaSheet? _solfa;
    [ObservableProperty] private bool _hasSolfa;

    // ===== Lecture audio (PlaybackService du mobile) =====
    [ObservableProperty] private ObservableCollection<Playback> _playbacks = new();
    [ObservableProperty] private Playback? _selectedPlayback;
    [ObservableProperty] private bool _isPlaying;
    [ObservableProperty] private string _playingLabel = "";
    [ObservableProperty] private string _playerStatus = "";
    [ObservableProperty] private bool _isDownloading;

    public bool HasPlaybacks => Playbacks.Count > 0;
    public bool HasPlayer => IsPlaying || PlayerStatus.Length > 0;
    public bool CanPlayInternally => _player.CanPlayInternally;

    /// <summary>Le mini-lecteur global s'affiche pendant la lecture audio.</summary>
    public bool ShowMiniPlayer => IsPlaying && PlayingLabel.Length > 0;

    partial void OnPlaybacksChanged(ObservableCollection<Playback> value) =>
        OnPropertyChanged(nameof(HasPlaybacks));

    partial void OnIsPlayingChanged(bool value)
    {
        OnPropertyChanged(nameof(HasPlayer));
        OnPropertyChanged(nameof(ShowMiniPlayer));
    }

    partial void OnPlayingLabelChanged(string value) =>
        OnPropertyChanged(nameof(ShowMiniPlayer));
    partial void OnPlayerStatusChanged(string value) => OnPropertyChanged(nameof(HasPlayer));

    // ===== Confort de lecture (boutons A- / A+) =====
    [ObservableProperty] private double _songFontSize = 30;
    [ObservableProperty] private double _songLineHeight = 50;

    partial void OnSongFontSizeChanged(double value) =>
        SongLineHeight = Math.Round(value * 1.65, 1);

    [RelayCommand]
    private void IncreaseFont() => SongFontSize = Math.Min(60, SongFontSize + 2);

    [RelayCommand]
    private void DecreaseFont() => SongFontSize = Math.Max(16, SongFontSize - 2);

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
            Solfa = _db.GetSolfa(song.Id);
            HasSolfa = Solfa is not null && Solfa.Lines.Count > 0;
            SongIndex = _allSongs.FindIndex(s => s.Id == song.Id);
            LoadPlaybacks(song);
            Status = "";
        }
        catch (Exception ex)
        {
            Status = "Fihirana : " + ex.Message;
        }
    }

    /// <summary>
    /// Détecte un libellé de hira dans un texte libre ("FFPM 790",
    /// "Hira 140: 1", "Antema 5"…) et l'ouvre. Utilisé par le détecteur
    /// central de MainViewModel (accueil, mofonaina, recherche).
    /// </summary>
    public bool TryOpenLabel(string? label)
    {
        if (string.IsNullOrWhiteSpace(label)) return false;

        var match = SongLabelPattern.Match(label);
        if (!match.Success) return false;

        var category = WorshipDatabase.NormalizeCategory(match.Groups[1].Value);
        if (!int.TryParse(match.Groups[2].Value, out var number)) return false;
        return OpenByNumber(category, number);
    }

    private static readonly Regex SongLabelPattern = new(
        @"\b(ffpm|ff|antema|tsanta|safif|fif|hira)\b[^\d]*(\d+)",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    /// <summary>Ouvre un hira par catégorie + numéro, depuis n'importe où.</summary>
    public bool OpenByNumber(string category, int number)
    {
        EnsureLoaded();

        var target = WorshipDatabase.NormalizeCategory(category);
        if (!Categories.Contains(target)) target = (category ?? "").Trim().ToUpperInvariant();
        if (!Categories.Contains(target)) target = SelectedCategory;
        if (target.Length == 0) return false;

        if (!string.Equals(SelectedCategory, target, StringComparison.Ordinal))
        {
            SelectedCategory = target;
            LoadCategory(target);
        }

        var song = _allSongs.FirstOrDefault(s => s.Number == number);
        if (song is null)
        {
            Status = $"Tsy hita ny hira {target} {number}.";
            return false;
        }

        OpenSong(song);
        return true;
    }

    // =========================================================
    // AUDIO
    // =========================================================

    private void LoadPlaybacks(Song song)
    {
        _player.Stop();
        Playbacks = new ObservableCollection<Playback>(
            _playbackRepo.GetAll(song.Category, song.Number));
        SelectedPlayback = Playbacks.FirstOrDefault();
        PlayerStatus = Playbacks.Count == 0
            ? "Tsy misy feo voatahiry — alaina amin'ny serveur na ampidirina."
            : "";
        PlayingLabel = "";
    }

    [RelayCommand]
    private void PlayPlayback(Playback? playback)
    {
        playback ??= SelectedPlayback;
        if (playback is null)
        {
            PlayerStatus = "Tsy misy feo voafidy.";
            return;
        }

        SelectedPlayback = playback;
        var title = SelectedSong is null
            ? playback.DisplayLabel(0)
            : $"{SongTitle} · {playback.DisplayLabel(0)}";
        _player.Play(playback.FilePath, title);
        PlayingLabel = _player.IsPlaying ? title : "";
        PlayerStatus = _player.Status;
        IsPlaying = _player.IsPlaying;
    }

    /// <summary>
    /// Ouvre un hira par son libellé et joue sa première version audio,
    /// sans changer de page (session de programme).
    /// </summary>
    public bool PlaySongLabel(string? label)
    {
        if (!TryOpenLabel(label)) return false;

        var playback = Playbacks.FirstOrDefault();
        if (playback is null)
        {
            PlayerStatus = "Tsy misy feo voatahiry ho an'ity hira ity.";
            return false;
        }

        PlayPlayback(playback);
        return IsPlaying;
    }

    [RelayCommand]
    private void StopPlayback()
    {
        _player.Stop();
        IsPlaying = false;
        PlayingLabel = "";
        PlayerStatus = "";
    }

    /// <summary>Télécharge la version serveur, l'enregistre et la joue.</summary>
    [RelayCommand]
    private async Task PlayServerAsync()
    {
        if (SelectedSong is null || IsDownloading) return;

        var placeholder = new Playback
        {
            Category = SelectedSong.Category,
            Number = SelectedSong.Number,
            Title = SelectedSong.DisplayTitle,
            Source = Playback.SourceServer,
            Label = "Serveur"
        };

        IsDownloading = true;
        PlayerStatus = "Maka ny feo amin'ny serveur…";
        try
        {
            var path = await _playbackRepo.DownloadAsync(placeholder);
            _playbackRepo.Add(placeholder.Category, placeholder.Number, placeholder.Title,
                path, Playback.SourceServer, "Serveur");
            LoadPlaybacks(SelectedSong);
            SelectedPlayback = Playbacks.FirstOrDefault();
            PlayPlayback(SelectedPlayback);
            PlayerStatus = "Voatahiry ny feo avy amin'ny serveur.";
        }
        catch (Exception ex)
        {
            PlayerStatus = "Tsy afaka naka ny feo : " + ex.Message;
        }
        finally
        {
            IsDownloading = false;
        }
    }

    /// <summary>Importe un fichier audio choisi sur le PC.</summary>
    public void ImportPlayback(string sourcePath)
    {
        if (SelectedSong is null) return;
        try
        {
            var path = _playbackRepo.ImportFile(sourcePath, SelectedSong.Category, SelectedSong.Number);
            _playbackRepo.Add(SelectedSong.Category, SelectedSong.Number,
                SelectedSong.DisplayTitle, path, Playback.SourceLocal,
                Path.GetFileNameWithoutExtension(sourcePath));
            LoadPlaybacks(SelectedSong);
            SelectedPlayback = Playbacks.FirstOrDefault();
            PlayerStatus = "Nampidirina ny fichier : " + Path.GetFileName(sourcePath);
        }
        catch (Exception ex)
        {
            PlayerStatus = "Tsy afaka nampiditra : " + ex.Message;
        }
    }

    [RelayCommand]
    private void RemovePlayback(Playback? playback)
    {
        if (playback is null) return;
        if (IsPlaying && PlayingLabel.StartsWith(SongTitle, StringComparison.Ordinal))
            StopPlayback();
        _playbackRepo.Remove(playback.Id);
        if (SelectedSong is not null) LoadPlaybacks(SelectedSong);
    }

    [RelayCommand]
    private void CloseSong()
    {
        _player.Stop();
        SelectedSong = null;
        Verses = new ObservableCollection<SongVerse>();
        Authors = "";
        Solfa = null;
        HasSolfa = false;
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
