using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using BaibolyDesktop.Data;
using BaibolyDesktop.Models;
using BaibolyDesktop.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace BaibolyDesktop.ViewModels;

/// <summary>
/// Équivalent desktop de MofonainaActivity : méditation quotidienne
/// récupérée depuis https://www.fjkm.mg, affichée avec la même structure
/// que le mobile (titre, date, fitarihana, mofonaina anio, hira,
/// réflexion, auteur) et réglée pour une lecture confortable sur PC.
/// </summary>
public partial class MofonainaViewModel : ObservableObject
{
    private readonly MofonainaRepository _repository = new();
    private readonly Action<BibleRefParser.ParsedRef> _openReference;
    private bool _loaded;

    public MofonainaViewModel(Action<BibleRefParser.ParsedRef> openReference)
    {
        _openReference = openReference;
    }

    [ObservableProperty] private bool _isLoading;
    [ObservableProperty] private bool _hasContent;
    [ObservableProperty] private string _status = "";
    [ObservableProperty] private string _title = "";
    [ObservableProperty] private string _date = "";
    [ObservableProperty] private string _readingReference = "";
    [ObservableProperty] private string _verseOfDayReference = "";
    [ObservableProperty] private string _author = "";

    [ObservableProperty] private ObservableCollection<string> _songs = new();
    [ObservableProperty] private ObservableCollection<ReflectionSection> _sections = new();

    /// <summary>Jours déjà téléchargés (hors-ligne), affichés sur l'accueil.</summary>
    [ObservableProperty] private ObservableCollection<MofonainaArchiveEntry> _archive = new();

    /// <summary>Vrai quand on relit un jour archivé plutôt que celui du jour.</summary>
    [ObservableProperty] private bool _isArchived;
    [ObservableProperty] private string _archiveLabel = "";

    public bool HasArchive => Archive.Count > 0;

    partial void OnArchiveChanged(ObservableCollection<MofonainaArchiveEntry> value) =>
        OnPropertyChanged(nameof(HasArchive));

    public BibleRefParser.ParsedRef? Reading { get; private set; }
    public BibleRefParser.ParsedRef? VerseOfDay { get; private set; }

    public bool HasReading => Reading is not null;
    public bool HasVerseOfDay => VerseOfDay is not null;
    public bool HasStatus => Status.Length > 0;
    public bool HasSongs => Songs.Count > 0;
    public bool HasAuthor => Author.Length > 0;

    partial void OnStatusChanged(string value) => OnPropertyChanged(nameof(HasStatus));
    partial void OnSongsChanged(ObservableCollection<string> value) => OnPropertyChanged(nameof(HasSongs));

    // ===== Confort de lecture =====
    // Taille réglable (boutons A- / A+), interligne proportionnel : la
    // lecture d'un long texte reste aérée quel que soit l'écran.
    [ObservableProperty] private double _textSize = 17;

    public double LineHeight => Math.Round(TextSize * 1.65, 1);

    partial void OnTextSizeChanged(double value) => OnPropertyChanged(nameof(LineHeight));

    [RelayCommand]
    private void IncreaseTextSize() => TextSize = Math.Min(26, TextSize + 1);

    [RelayCommand]
    private void DecreaseTextSize() => TextSize = Math.Max(14, TextSize - 1);

    // ===== Chargement =====

    /// <summary>Charge une seule fois (le cache est ensuite instantané).</summary>
    public Task EnsureLoadedAsync()
    {
        if (_loaded) return Task.CompletedTask;
        _loaded = true;
        return LoadAsync();
    }

    [RelayCommand]
    private async Task RefreshAsync()
    {
        _loaded = true;
        await LoadAsync();
    }

    /// <summary>Recharge la liste des jours archivés (lecture disque, sans réseau).</summary>
    public void RefreshArchive() =>
        Archive = new ObservableCollection<MofonainaArchiveEntry>(_repository.GetArchive().Take(10));

    /// <summary>Affiche un jour déjà téléchargé, sans aucun accès réseau.</summary>
    public bool ShowArchive(MofonainaArchiveEntry entry)
    {
        var data = _repository.ReadArchive(entry);
        if (data is null)
        {
            Status = $"Tsy hita ny mofonaina tamin'ny {entry.Label}.";
            return false;
        }

        _loaded = true;
        Apply(data);
        IsArchived = true;
        ArchiveLabel = entry.Label;
        Status = "";
        return true;
    }

    /// <summary>Quitte l'archive et revient à la méditation du jour.</summary>
    [RelayCommand]
    private async Task GoTodayAsync()
    {
        IsArchived = false;
        _loaded = true;
        await LoadAsync();
    }

    private async Task LoadAsync()
    {
        IsLoading = true;
        Status = "Maka ny mofonaina…";

        try
        {
            var data = await _repository.GetAsync();
            Apply(data);
            IsArchived = false;
            Status = "";
            RefreshArchive();
        }
        catch (Exception ex)
        {
            HasContent = false;
            Status = "Tsy afaka naka ny mofonaina : " + ex.Message;
        }
        finally
        {
            IsLoading = false;
        }
    }

    private void Apply(MofonainaData data)
    {
        Title = data.Title ?? "";
        Date = data.Date ?? "";
        Author = data.Author ?? "";

        Reading = data.BibleReading1;
        ReadingReference = data.BibleReading1?.Display ?? "";

        VerseOfDay = data.VerseOfDay;
        VerseOfDayReference = data.VerseOfDay?.Display ?? "";

        var songs = new ObservableCollection<string>();
        if (data.Song1 is not null) songs.Add(FormatSong(data.Song1));
        if (data.Song2 is not null) songs.Add(FormatSong(data.Song2));
        Songs = songs;

        Sections = new ObservableCollection<ReflectionSection>(data.Sections);
        HasContent = data.Sections.Count > 0 || !string.IsNullOrWhiteSpace(data.Title);

        OnPropertyChanged(nameof(HasReading));
        OnPropertyChanged(nameof(HasVerseOfDay));
        OnPropertyChanged(nameof(HasAuthor));
    }

    /// <summary>Même libellé que setupSong() côté mobile : "FFPM 790".</summary>
    private static string FormatSong(Song song) =>
        $"{song.Category.ToUpperInvariant()} {song.Number}";

    [RelayCommand]
    private void OpenReading()
    {
        if (Reading is not null) _openReference(Reading);
    }

    [RelayCommand]
    private void OpenVerseOfDay()
    {
        if (VerseOfDay is not null) _openReference(VerseOfDay);
    }
}
