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
/// que le mobile (titre, date, fitarihana, article, accès hira,
/// réflexion, auteur) et réglée pour une lecture confortable sur PC.
/// </summary>
public partial class MofonainaViewModel : ObservableObject
{
    private readonly MofonainaRepository _repository = new();
    private readonly Action<BibleRefParser.ParsedRef> _openReference;
    private readonly Action? _openPage;
    private readonly Action<string>? _openAny;
    private readonly Action<string, int>? _openSong;
    private bool _loaded;

    public MofonainaViewModel(Action<BibleRefParser.ParsedRef> openReference,
                              Action? openPage = null,
                              Action<string>? openAny = null,
                              Action<string, int>? openSong = null)
    {
        _openReference = openReference;
        _openPage = openPage;
        _openAny = openAny;
        _openSong = openSong;
    }

    [ObservableProperty] private bool _isLoading;
    [ObservableProperty] private bool _hasContent;
    [ObservableProperty] private string _status = "";
    [ObservableProperty] private string _title = "";
    [ObservableProperty] private string _date = "";
    [ObservableProperty] private string _readingReference = "";
    [ObservableProperty] private string _author = "";

    [ObservableProperty] private ObservableCollection<MofonainaSong> _songs = new();
    [ObservableProperty] private ObservableCollection<string> _readingParagraphs = new();
    [ObservableProperty] private ObservableCollection<ReflectionSection> _sections = new();

    /// <summary>Étapes de la liturgie (lecture, hira, vavaka…) pour l'aperçu.</summary>
    [ObservableProperty] private ObservableCollection<MofonainaStep> _previewSteps = new();

    /// <summary>Jours déjà téléchargés (hors-ligne), affichés sur l'accueil.</summary>
    [ObservableProperty] private ObservableCollection<MofonainaArchiveEntry> _archive = new();

    /// <summary>Vrai quand on relit un jour archivé plutôt que celui du jour.</summary>
    [ObservableProperty] private bool _isArchived;
    [ObservableProperty] private string _archiveLabel = "";

    public bool HasArchive => Archive.Count > 0;

    partial void OnArchiveChanged(ObservableCollection<MofonainaArchiveEntry> value) =>
        OnPropertyChanged(nameof(HasArchive));

    public BibleRefParser.ParsedRef? Reading { get; private set; }

    /// <summary>Référence seule du verset du jour ("Sal 32:7-10").</summary>
    public string VerseOfDayReference => Reading?.Display ?? "";

    public bool HasReading => Reading is not null;
    public bool HasVerseOfDay => VerseOfDayReference.Length > 0;
    public bool HasReadingText => ReadingParagraphs.Count > 0;
    public bool HasStatus => Status.Length > 0;
    public bool HasSongs => Songs.Count > 0;
    public bool HasAuthor => Author.Length > 0;
    public bool HasPreviewSteps => PreviewSteps.Count > 0;

    public MofonainaSong? Song1 => Songs.Count > 0 ? Songs[0] : null;
    public MofonainaSong? Song2 => Songs.Count > 1 ? Songs[1] : null;
    public bool HasSong1 => Song1 is not null;
    public bool HasSong2 => Song2 is not null;

    partial void OnPreviewStepsChanged(ObservableCollection<MofonainaStep> value) =>
        OnPropertyChanged(nameof(HasPreviewSteps));

    partial void OnStatusChanged(string value) => OnPropertyChanged(nameof(HasStatus));
    partial void OnSongsChanged(ObservableCollection<MofonainaSong> value)
    {
        OnPropertyChanged(nameof(HasSongs));
        OnPropertyChanged(nameof(Song1));
        OnPropertyChanged(nameof(Song2));
        OnPropertyChanged(nameof(HasSong1));
        OnPropertyChanged(nameof(HasSong2));
    }

    partial void OnReadingParagraphsChanged(ObservableCollection<string> value) =>
        OnPropertyChanged(nameof(HasReadingText));

    // ===== Confort de lecture =====
    // Taille réglable (boutons A- / A+), interligne proportionnel : la
    // lecture d'un long texte reste aérée quel que soit l'écran.
    [ObservableProperty] private double _textSize = 19;

    public double LineHeight => Math.Round(TextSize * 1.65, 1);

    partial void OnTextSizeChanged(double value) => OnPropertyChanged(nameof(LineHeight));

    [RelayCommand]
    private void IncreaseTextSize() => TextSize = Math.Min(34, TextSize + 1);

    [RelayCommand]
    private void DecreaseTextSize() => TextSize = Math.Max(16, TextSize - 1);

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

        // Le bloc biblique (div.soratra-masina) donne le verset du jour ;
        // la première étape de la liturgie sert de repli.
        Reading = data.VerseOfDay ?? data.BibleReading1;
        ReadingReference = Reading?.Display ?? "";

        var songs = new ObservableCollection<MofonainaSong>();
        if (data.Song1 is not null) songs.Add(BuildSongLink(data.Song1));
        if (data.Song2 is not null && data.Song2.Number != data.Song1?.Number)
            songs.Add(BuildSongLink(data.Song2));
        Songs = songs;

        ReadingParagraphs = new ObservableCollection<string>(data.ReadingParagraphs);
        Sections = new ObservableCollection<ReflectionSection>(data.Sections);
        PreviewSteps = BuildPreviewSteps(data);
        HasContent = data.Sections.Count > 0 || !string.IsNullOrWhiteSpace(data.Title);

        OnPropertyChanged(nameof(HasReading));
        OnPropertyChanged(nameof(VerseOfDayReference));
        OnPropertyChanged(nameof(HasVerseOfDay));
        OnPropertyChanged(nameof(HasReadingText));
        OnPropertyChanged(nameof(HasAuthor));
    }

    /// <summary>
    /// Construit l'aperçu de la liturgie avec les libellés exacts du site
    /// ("Sal 24.7-10", "Hira 140: 1", "Vavaka", "Mofonaina"…).
    /// Repli sur les données déjà extraites pour les anciens caches.
    /// </summary>
    private ObservableCollection<MofonainaStep> BuildPreviewSteps(MofonainaData data)
    {
        var liturgy = data.Liturgy
            .Where(item => !string.IsNullOrWhiteSpace(item))
            .Select(item => item.Trim())
            .ToList();

        if (liturgy.Count == 0)
        {
            if (data.BibleReading1 is not null)
                liturgy.Add(data.BibleReading1.Display.Replace(':', '.'));
            if (data.Song1 is not null)
                liturgy.Add($"Hira {data.Song1.Number}");
            liturgy.Add("Mofonaina");
            if (data.Song2 is not null)
                liturgy.Add($"Hira {data.Song2.Number}");
        }

        var steps = new List<MofonainaStep>();
        foreach (var raw in liturgy)
        {
            var title = raw;
            var stepTitle = raw;
            var lower = title.ToLowerInvariant();
            var isSong = lower.StartsWith("hira") || lower.StartsWith("ffpm") ||
                         lower.StartsWith("ff ") || lower.StartsWith("antema") ||
                         lower.StartsWith("tsanta") || lower.StartsWith("safif");
            var isPrayer = lower.StartsWith("vavaka");
            var isArticle = lower.StartsWith("mofonaina");
            var isReading = !isSong && !isPrayer && !isArticle;

            // Les vavaka et l'article ne sont pas repris en puces :
            // l'article a son propre aperçu avec le texte récupéré.
            if (isPrayer || isArticle) continue;

            steps.Add(new MofonainaStep
            {
                Title = title,
                Subtitle = isSong ? "Hira"
                    : isPrayer ? ""
                    : "Salamo",
                IsReading = isReading,
                IsSong = isSong,
                IsPrayer = isPrayer,
                IsArticle = isArticle,
                TintBackground = isSong || isArticle ? "#FBEDDD"
                    : isPrayer ? "#F4EFE4"
                    : "#E7EDEC",
                TintForeground = isSong || isArticle ? "#A9702F"
                    : isPrayer ? "#8A5A24"
                    : "#264653",
                // Détecteur unique : une référence ("Sal 24.7-10") ou un
                // hira ("Hira 140") s'ouvre directement ; le reste
                // (Mofonaina, Vavaka) laisse la page Mofonaina s'afficher.
                Command = _openAny is not null
                    ? new RelayCommand(() => _openAny(stepTitle))
                    : isReading ? OpenReadingCommand : OpenPageCommand
            });
        }

        return new ObservableCollection<MofonainaStep>(steps);
    }

    /// <summary>Même libellé que setupSong() côté mobile : "FFPM 790".</summary>
    private static string FormatSong(Song song) =>
        $"{song.Category.ToUpperInvariant()} {song.Number}";

    private MofonainaSong BuildSongLink(Song song) => new()
    {
        Label = FormatSong(song),
        Category = song.Category,
        Number = song.Number,
        Command = _openSong is null
            ? null
            : new RelayCommand(() => _openSong(song.Category, song.Number))
    };

    /// <summary>Ouvre la page Mofonaina depuis l'aperçu de l'accueil.</summary>
    [RelayCommand]
    private void OpenPage() => _openPage?.Invoke();

    [RelayCommand]
    private void OpenReading()
    {
        if (Reading is not null) _openReference(Reading);
    }
}
