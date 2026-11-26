using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Threading;
using BaibolyDesktop.Data;
using BaibolyDesktop.Models;
using BaibolyDesktop.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace BaibolyDesktop.ViewModels;

/// <summary>
/// Équivalent "MainActivity + AiExplanationActivity" côté desktop :
/// accueil (lecture du jour, perikopa, historique), navigation
/// livre/toko/verset, recherche, projection et explication IA.
/// </summary>
public partial class MainViewModel : ObservableObject
{
    private readonly BibleDatabase _database = new();
    private readonly MarkRepository _marks = new();

    public ProjectionViewModel Projection { get; }
    public MofonainaViewModel MofonainaPage { get; }
    public FihiranaViewModel Fihirana { get; }
    public FanekenaViewModel Fanekena { get; }
    public HistoryViewModel HistoryPage { get; }
    public AppSettings Settings { get; }

    /// <summary>Demande d'ouverture du chat IA (gérée par la fenêtre).</summary>
    public event Action<string?>? OpenAiRequested;

    // Page affichée par MainWindow.
    // 0 = accueil, 1 = baiboly, 2 = recherche, 3 = mofonaina,
    // 4 = fihirana, 5 = fanekena, 6 = réglages, 7 = historique
    [ObservableProperty] private int _currentPage;

    // ===== Panneaux (sidebar gauche / aperçu projection droite) =====
    [ObservableProperty] private bool _sidebarOpen;
    [ObservableProperty] private bool _projectionPanelOpen;

    [RelayCommand] private void ToggleSidebar() => SidebarOpen = !SidebarOpen;
    [RelayCommand] private void ToggleProjectionPanel() => ProjectionPanelOpen = !ProjectionPanelOpen;

    public bool IsHome => CurrentPage == 0;
    public bool IsBible => CurrentPage == 1;
    public bool IsSearch => CurrentPage == 2;
    public bool IsMofonaina => CurrentPage == 3;
    public bool IsFihirana => CurrentPage == 4;
    public bool IsFanekena => CurrentPage == 5;
    public bool IsSettings => CurrentPage == 6;
    public bool IsHistory => CurrentPage == 7;

    partial void OnCurrentPageChanged(int value)
    {
        OnPropertyChanged(nameof(IsHome));
        OnPropertyChanged(nameof(IsBible));
        OnPropertyChanged(nameof(IsSearch));
        OnPropertyChanged(nameof(IsMofonaina));
        OnPropertyChanged(nameof(IsFihirana));
        OnPropertyChanged(nameof(IsFanekena));
        OnPropertyChanged(nameof(IsSettings));
        OnPropertyChanged(nameof(IsHistory));
    }

    /// <summary>
    /// Grille des livres (deux colonnes AT / NT, cartes teintées) ou
    /// sélecteur compact toko + andininy + aperçu.
    /// </summary>
    [ObservableProperty] private bool _isBookPicker = true;

    // ===== Livre / toko / verset =====
    [ObservableProperty] private ObservableCollection<Book> _books = new();
    public ObservableCollection<Book> OldTestamentBooks { get; } = new();
    public ObservableCollection<Book> NewTestamentBooks { get; } = new();
    [ObservableProperty] private Book? _selectedBook;
    [ObservableProperty] private ObservableCollection<Chapter> _chapters = new();
    [ObservableProperty] private Chapter? _selectedChapter;
    [ObservableProperty] private ObservableCollection<Verse> _verses = new();

    // ===== Sélection de plage : toko + andininy voalohany + andininy farany =====
    // Les nombres ne sont plus affichés en grille : la vue utilise trois
    // listes compactes et montre un aperçu du passage choisi.
    [ObservableProperty] private ObservableCollection<int> _verseNumbers = new();
    [ObservableProperty] private ObservableCollection<int> _endVerseNumbers = new();
    [ObservableProperty] private int _startVerse = 1;
    [ObservableProperty] private int _endVerse = 1;
    [ObservableProperty] private string _selectionPreview = "";

    /// <summary>Référence construite à partir du toko et de la plage choisie.</summary>
    public string SelectionReference
    {
        get
        {
            if (SelectedBook is null || SelectedChapter is null) return "Baiboly";

            var reference = $"{SelectedBook.ShortName} {SelectedChapter.Number}";
            if (StartVerse <= 0) return reference;

            reference += $":{StartVerse}";
            return EndVerse <= StartVerse ? reference : $"{reference}-{EndVerse}";
        }
    }

    // ===== Lecture plein écran (texte seul) et taille du texte =====
    [ObservableProperty] private bool _isReaderFullscreen;
    [ObservableProperty] private double _readerFontSize = 24;
    [ObservableProperty] private double _fullscreenFontSize = 34;
    [ObservableProperty] private bool _oneVersePerLine;
    [ObservableProperty] private bool _showVerseNumbers = true;

    // Option de confort : marges larges autour du texte biblique.
    [ObservableProperty] private bool _bibleWideMargins;

    public Thickness ReaderTextPadding => BibleWideMargins
        ? new Thickness(56, 10, 56, 40)
        : new Thickness(10, 8, 10, 32);

    public double ReaderMaxWidth => BibleWideMargins ? 1000 : 1600;

    partial void OnBibleWideMarginsChanged(bool value)
    {
        OnPropertyChanged(nameof(ReaderTextPadding));
        OnPropertyChanged(nameof(ReaderMaxWidth));
        PersistSettings();
    }
    [ObservableProperty] private ObservableCollection<Verse> _readingVerses = new();
    [ObservableProperty] private string _readingReference = "";
    private bool _fullscreenFontSeeded;
    private bool _settingsReady;

    // Vrai quand le lecteur a été ouvert par une référence directe (accueil,
    // recherche, mofonaina…). La fermeture ne doit alors pas laisser
    // l'utilisateur devant le choix du chapitre par surprise.
    private bool _readerOpenedDirect;

    public bool HasVerses => Verses.Count > 0;

    public string ReaderReference =>
        SelectedBook is null || SelectedChapter is null
            ? "Baiboly"
            : $"{SelectedBook.ShortName} {SelectedChapter.Number}";

    /// <summary>Référence d'un verset ("Gen 1:16").</summary>
    public string VerseReference(Verse verse) =>
        SelectedBook is null || SelectedChapter is null
            ? verse.Number.ToString()
            : $"{SelectedBook.ShortName} {SelectedChapter.Number}:{verse.Number}";

    // ===== Accueil =====
    [ObservableProperty] private string _monthLabel = "";
    [ObservableProperty] private string _monthTheme = "";
    [ObservableProperty] private string _memoryVerse = "";
    [ObservableProperty] private string _dailyReference = "";
    [ObservableProperty] private string _dailyPreview = "";
    [ObservableProperty] private string _dailyLabel = "";
    [ObservableProperty] private string _perikopaName = "";
    [ObservableProperty] private string _perikopaDetail = "";
    [ObservableProperty] private ObservableCollection<string> _perikopaReadings = new();
    [ObservableProperty] private ObservableCollection<History> _recentHistory = new();
    public bool HasHistory => RecentHistory.Count > 0;

    // ===== Recherche =====
    [ObservableProperty] private string _searchQuery = "";
    [ObservableProperty] private ObservableCollection<SearchResult> _searchResults = new();
    [ObservableProperty] private string _searchStatus = "";

    // ===== État =====
    [ObservableProperty] private string _status = "";
    [ObservableProperty] private string _settingsSaved = "";
    public bool HasSettingsSaved => SettingsSaved.Length > 0;

    partial void OnSettingsSavedChanged(string value) =>
        OnPropertyChanged(nameof(HasSettingsSaved));

    public bool DatabaseExists => _database.Exists;
    public string PairingUrl => Server.PairingUrl;
    public RemoteControlServer Server { get; }

    public MainViewModel(ProjectionViewModel projection)
    {
        Projection = projection;
        Settings = SettingsService.Load();
        SelectedBackground = FindBackground(Settings.BackgroundImage);
        ReaderFontSize = Math.Clamp(Settings.ReaderFontSize, 14, 100);
        FullscreenFontSize = Math.Clamp(Settings.FullscreenFontSize, 18, 150);
        OneVersePerLine = Settings.OneVersePerLine;
        ShowVerseNumbers = Settings.ShowVerseNumbers;
        BibleWideMargins = Settings.BibleWideMargins;
        _settingsReady = true;

        MofonainaPage = new MofonainaViewModel(OpenParsedReference, GoMofonaina, OpenAny, OpenSong);
        Fihirana = new FihiranaViewModel();
        Fanekena = new FanekenaViewModel();
        HistoryPage = new HistoryViewModel(item => OpenHistory(item));

        // Les commandes du mobile arrivent sur un thread Kestrel : on les
        // rebascule toujours sur le thread UI avant de toucher l'état
        // (l'équivalent du runOnUiThread côté Android).
        Server = new RemoteControlServer(cmd => Dispatcher.UIThread.Post(() => HandleRemoteCommand(cmd)));
    }

    /// <summary>Chargement initial : livres, accueil, historique + serveur WiFi.</summary>
    public async Task LoadAsync()
    {
        if (!_database.Exists)
        {
            // À copier une seule fois depuis le projet Android.
            Status = "data/baiboly_mg.db tsy hita — copier app/src/main/assets/baiboly_mg.db (projet Android) vers data/baiboly_mg.db";
        }
        else
        {
            try
            {
                Books = new ObservableCollection<Book>(_database.GetAllBooks("mg"));
                Status = $"{Books.Count} boky voaloady";
                LoadHome();
                // Les mofonaina déjà téléchargés restent consultables hors-ligne.
                MofonainaPage.RefreshArchive();
                // Aperçu sur l'accueil (comme la carte Mofonaina du mobile) :
                // chargement en tâche de fond, le cache répond tout de suite.
                _ = MofonainaPage.EnsureLoadedAsync();
            }
            catch (Exception ex)
            {
                Status = $"DB : {ex.Message}";
            }
        }

        try
        {
            await Server.StartAsync();
        }
        catch (Exception ex)
        {
            Status += $" - serveur (port {RemoteControlServer.DefaultPort}) tsy atomboka : {ex.Message}";
        }
        OnPropertyChanged(nameof(PairingUrl));
    }

    [RelayCommand] private void GoHome() => CurrentPage = 0;

    [RelayCommand]
    private void GoBible()
    {
        // Comme le mobile : on arrive sur le choix des livres.
        CurrentPage = 1;
        IsBookPicker = true;
        _readerOpenedDirect = false;
    }

    [RelayCommand] private void GoSearch() => CurrentPage = 2;

    [RelayCommand]
    private void GoSettings()
    {
        SettingsSaved = "";
        CurrentPage = 6;
    }

    [RelayCommand]
    private void GoHistory()
    {
        HistoryPage.Load();
        CurrentPage = 7;
    }

    /// <summary>Sauvegarde immédiate des réglages de lecture.</summary>
    private void PersistSettings()
    {
        if (!_settingsReady) return;
        Settings.ReaderFontSize = ReaderFontSize;
        Settings.FullscreenFontSize = FullscreenFontSize;
        Settings.OneVersePerLine = OneVersePerLine;
        Settings.ShowVerseNumbers = ShowVerseNumbers;
        Settings.BibleWideMargins = BibleWideMargins;
        SettingsService.Save(Settings);
    }

    partial void OnReaderFontSizeChanged(double value) => PersistSettings();
    partial void OnFullscreenFontSizeChanged(double value) => PersistSettings();
    partial void OnOneVersePerLineChanged(bool value) => PersistSettings();
    partial void OnShowVerseNumbersChanged(bool value) => PersistSettings();

    [RelayCommand]
    private void ResetReaderSettings()
    {
        ReaderFontSize = 26;
        FullscreenFontSize = 36;
        OneVersePerLine = false;
        ShowVerseNumbers = true;
        BibleWideMargins = false;
        SettingsService.Save(Settings);
        SettingsSaved = "Naverina ny réglages de lecture.";
    }

    [RelayCommand]
    private void OpenAiChat(string? prompt = null) =>
        OpenAiRequested?.Invoke(prompt);

    [RelayCommand]
    private void GoFihirana()
    {
        CurrentPage = 4;
        Fihirana.EnsureLoaded();
    }

    [RelayCommand]
    private void GoFanekena()
    {
        CurrentPage = 5;
        Fanekena.EnsureLoaded();
    }

    [RelayCommand]
    private void ShowBookPicker()
    {
        IsBookPicker = true;
        _readerOpenedDirect = false;
    }

    [RelayCommand]
    private void SelectBook(Book? book)
    {
        if (book is null) return;
        if (SelectedBook?.Id == book.Id)
        {
            IsBookPicker = false;
            return;
        }
        SelectedBook = book;
        IsBookPicker = false;
    }

    [RelayCommand]
    private void GoMofonaina()
    {
        CurrentPage = 3;
        // Chargement en arrière-plan : l'UI reste réactive et la lecture
        // démarre dès que le contenu (ou le cache du jour) est prêt.
        _ = MofonainaPage.EnsureLoadedAsync();
        // L'aperçu de l'accueil a pu échouer hors-ligne : on relance.
        if (!MofonainaPage.HasContent && !MofonainaPage.IsLoading)
            _ = MofonainaPage.RefreshCommand.ExecuteAsync(null);
    }

    /// <summary>Ouvre un mofonaina d'un jour précédent depuis l'accueil.</summary>
    [RelayCommand]
    private void OpenMofonainaDay(MofonainaArchiveEntry? entry)
    {
        if (entry is null) return;
        CurrentPage = 3;
        MofonainaPage.ShowArchive(entry);
    }


    /// <summary>Envoie la lecture du mofonaina à la projection, sans navigation.</summary>
    [RelayCommand]
    private void ProjectMofonainaReading()
    {
        var parsed = MofonainaPage.Reading;
        if (parsed is null) return;
        try
        {
            var resolved = _database.ResolveParsedReference(parsed);
            if (resolved.Verses.Count == 0)
            {
                Status = $"Tsy hita ny andininy : {resolved.Reference}";
                return;
            }
            Projection.Show(resolved.Verses, resolved.Reference);
            AddHistory(resolved.Reference);
        }
        catch (Exception ex)
        {
            Status = $"{parsed.Display} : {ex.Message}";
        }
    }

    /// <summary>Envoie la lecture du jour à la projection sans quitter l'accueil.</summary>
    [RelayCommand]
    private void ProjectDailyReading()
    {
        if (string.IsNullOrWhiteSpace(DailyReference)) return;
        var parsed = BibleRefParser.Parse(DailyReference);
        if (parsed is null)
        {
            Status = $"Tsy fantatra ny andininy : {DailyReference}";
            return;
        }
        try
        {
            var resolved = _database.ResolveParsedReference(parsed);
            if (resolved.Verses.Count == 0)
            {
                Status = $"Tsy hita ny andininy : {resolved.Reference}";
                return;
            }
            Projection.Show(resolved.Verses, resolved.Reference);
            AddHistory(resolved.Reference);
        }
        catch (Exception ex)
        {
            Status = $"{parsed.Display} : {ex.Message}";
        }
    }

    [RelayCommand]
    private void OpenHistory(History? item)
    {
        if (item is not null) OpenReference(item.Reading);
    }


}
