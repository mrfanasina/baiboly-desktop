using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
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
    private readonly GeminiExplanationService _ai = new();

    public ProjectionViewModel Projection { get; }
    public MofonainaViewModel MofonainaPage { get; }
    public FihiranaViewModel Fihirana { get; }
    public FanekenaViewModel Fanekena { get; }

    // 0 = accueil, 1 = baiboly, 2 = recherche, 3 = mofonaina, 4 = fihirana, 5 = fanekena
    [ObservableProperty] private int _currentPage;

    public bool IsHome => CurrentPage == 0;
    public bool IsBible => CurrentPage == 1;
    public bool IsSearch => CurrentPage == 2;
    public bool IsMofonaina => CurrentPage == 3;
    public bool IsFihirana => CurrentPage == 4;
    public bool IsFanekena => CurrentPage == 5;

    partial void OnCurrentPageChanged(int value)
    {
        OnPropertyChanged(nameof(IsHome));
        OnPropertyChanged(nameof(IsBible));
        OnPropertyChanged(nameof(IsSearch));
        OnPropertyChanged(nameof(IsMofonaina));
        OnPropertyChanged(nameof(IsFihirana));
        OnPropertyChanged(nameof(IsFanekena));
    }

    /// <summary>
    /// Grille des livres (deux colonnes AT / NT, cartes teintées) ou
    /// lecteur toko + versets, comme la navigation mobile.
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

    // ===== Sélection de plage (toko + début + fin), comme ChapterFragment =====
    // 0 = choix du toko, 1 = andininy voalohany, 2 = andininy farany
    [ObservableProperty] private int _bibleStep;
    [ObservableProperty] private ObservableCollection<int> _verseNumbers = new();
    [ObservableProperty] private int _startVerse;
    [ObservableProperty] private int _endVerse;
    [ObservableProperty] private int _endChapter;

    // Toko manaraka, proposé pour la fin de plage (comme le mobile).
    [ObservableProperty] private Chapter? _nextChapter;
    [ObservableProperty] private ObservableCollection<int> _nextVerseNumbers = new();
    [ObservableProperty] private ObservableCollection<Verse> _nextVerses = new();

    public bool IsChapterStep => BibleStep == 0;
    public bool IsStartVerseStep => BibleStep == 1;
    public bool IsVerseStep => BibleStep > 0;
    public bool IsEndVerseStep => BibleStep == 2;
    public bool HasNextChapter => NextChapter is not null && NextVerseNumbers.Count > 0;
    public string StepLabel => BibleStep switch
    {
        1 => "Andininy faha :",
        2 => "Ka hatramin'ny :",
        _ => "Toko faha :"
    };

    partial void OnBibleStepChanged(int value)
    {
        OnPropertyChanged(nameof(IsChapterStep));
        OnPropertyChanged(nameof(IsStartVerseStep));
        OnPropertyChanged(nameof(IsVerseStep));
        OnPropertyChanged(nameof(IsEndVerseStep));
        OnPropertyChanged(nameof(StepLabel));
        OnPropertyChanged(nameof(SelectionReference));
    }

    partial void OnNextVerseNumbersChanged(ObservableCollection<int> value) =>
        OnPropertyChanged(nameof(HasNextChapter));

    /// <summary>Référence construite pas à pas ("Gen 1:10-2:5").</summary>
    public string SelectionReference
    {
        get
        {
            if (SelectedBook is null || SelectedChapter is null) return "Baiboly";

            var reference = $"{SelectedBook.ShortName} {SelectedChapter.Number}";
            if (StartVerse <= 0) return reference;

            reference += $":{StartVerse}";
            if (BibleStep < 2 || EndVerse <= 0) return reference;

            if (EndChapter > SelectedChapter.Number && NextChapter is not null)
                return $"{reference}-{EndChapter}:{EndVerse}";

            return EndVerse == StartVerse ? reference : $"{reference}-{EndVerse}";
        }
    }

    // ===== Lecture plein écran (texte seul) et taille du texte =====
    [ObservableProperty] private bool _isReaderFullscreen;
    [ObservableProperty] private double _readerFontSize = 21;
    [ObservableProperty] private double _fullscreenFontSize = 29;
    [ObservableProperty] private ObservableCollection<Verse> _readingVerses = new();
    [ObservableProperty] private string _readingReference = "";
    private bool _fullscreenFontSeeded;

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
    [ObservableProperty] private string _aiStatus = "";
    [ObservableProperty] private string _aiAnswer = "";
    public bool HasAiAnswer => AiAnswer.Length > 0;

    partial void OnAiAnswerChanged(string value) =>
        OnPropertyChanged(nameof(HasAiAnswer));

    public bool DatabaseExists => _database.Exists;
    public string PairingUrl => Server.PairingUrl;
    public RemoteControlServer Server { get; }

    public MainViewModel(ProjectionViewModel projection)
    {
        Projection = projection;
        MofonainaPage = new MofonainaViewModel(OpenParsedReference);
        Fihirana = new FihiranaViewModel();
        Fanekena = new FanekenaViewModel();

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
            Status += $" · serveur (port {RemoteControlServer.DefaultPort}) tsy atomboka : {ex.Message}";
        }
        OnPropertyChanged(nameof(PairingUrl));
    }

    private void LoadHome()
    {
        var today = DateOnly.FromDateTime(DateTime.Now);
        MonthLabel = $"{MalagasyMonth(today.Month)} {today.Year}";
        DailyLabel = $"Vakiteny anio · {today:dd/MM/yyyy}";

        try
        {
            MonthTheme = _database.GetMonthTheme(today) ?? "";
            MemoryVerse = _database.GetMemoryVerse(today) ?? "";
        }
        catch (Exception ex)
        {
            Status = $"Accueil : {ex.Message}";
        }

        try
        {
            DailyReference = _database.GetDailyReading(today) ?? "";
            if (DailyReference.Length > 0)
            {
                var resolved = _database.ResolveReference(DailyReference);
                var first = resolved.Verses.FirstOrDefault();
                DailyPreview = first is null
                    ? ""
                    : (first.Text.Length > 190 ? first.Text[..190] + "…" : first.Text);
            }
        }
        catch (Exception ex)
        {
            DailyReference = "";
            DailyPreview = "Tsy afaka novakiana ny vakiteny : " + ex.Message;
        }

        try
        {
            var perikopa = _database.GetTodayOrNextPerikopa(today);
            PerikopaName = perikopa.Readings.Count > 0 ? perikopa.Name : "Tsy misy perikopa";
            PerikopaDetail = perikopa.Readings.Count > 0
                ? $"{perikopa.Date} · {perikopa.Season}"
                : "";
            PerikopaReadings = new ObservableCollection<string>(perikopa.Readings);
        }
        catch (Exception ex)
        {
            PerikopaName = "Perikopa";
            PerikopaDetail = ex.Message;
        }

        RefreshHistory();
    }

    private void RefreshHistory()
    {
        try
        {
            RecentHistory = new ObservableCollection<History>(_database.GetRecentHistory(6));
        }
        catch
        {
            RecentHistory = new ObservableCollection<History>();
        }
        OnPropertyChanged(nameof(HasHistory));
    }

    // =====================================================
    // NAVIGATION
    // =====================================================

    partial void OnSelectedBookChanged(Book? value)
    {
        OnPropertyChanged(nameof(ReaderReference));
        if (value is null) return;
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
        if (value is null) return;
        Verses = new ObservableCollection<Verse>(_database.GetVerses(value.BookId, value.Number));
    }

    partial void OnVersesChanged(ObservableCollection<Verse> value)
    {
        OnPropertyChanged(nameof(HasVerses));
        OnPropertyChanged(nameof(ReaderReference));
        OnPropertyChanged(nameof(SelectionReference));

        // Nouveau toko : aucune plage choisie pour l'instant (comme le mobile).
        VerseNumbers = new ObservableCollection<int>(value.Select(v => v.Number));
        StartVerse = 0;
        EndVerse = 0;
        EndChapter = SelectedChapter?.Number ?? 0;
        NextVerses = new ObservableCollection<Verse>();
        NextVerseNumbers = new ObservableCollection<int>();
        NextChapter = NextChapterAfter(SelectedChapter);
    }

    private Chapter? NextChapterAfter(Chapter? chapter)
    {
        if (chapter is null) return null;
        var index = Chapters.IndexOf(chapter);
        return index >= 0 && index + 1 < Chapters.Count ? Chapters[index + 1] : null;
    }

    partial void OnStartVerseChanged(int value)
    {
        OnPropertyChanged(nameof(SelectionReference));
        // Une plage ne peut pas finir avant son début.
        if (EndVerse > 0 && EndVerse < value) EndVerse = value;
    }

    partial void OnEndVerseChanged(int value) =>
        OnPropertyChanged(nameof(SelectionReference));

    partial void OnEndChapterChanged(int value) =>
        OnPropertyChanged(nameof(SelectionReference));

    /// <summary>Texte du plein écran : plus grand par défaut, réglable 18 → 120.</summary>
    [RelayCommand]
    private void IncreaseReadingFont() =>
        FullscreenFontSize = Math.Min(120, FullscreenFontSize + 4);

    [RelayCommand]
    private void DecreaseReadingFont() =>
        FullscreenFontSize = Math.Max(18, FullscreenFontSize - 4);

    /// <summary>Plein écran : première ouverture un peu plus grande que le lecteur.</summary>
    private void OpenFullscreen()
    {
        if (!_fullscreenFontSeeded)
        {
            _fullscreenFontSeeded = true;
            FullscreenFontSize = Math.Clamp(ReaderFontSize + 12, 18, 120);
        }
        IsReaderFullscreen = true;
    }

    /// <summary>Plage sélectionnée pas à pas (miroir de ChapterFragment).</summary>
    [RelayCommand]
    private void ReadSelection()
    {
        if (SelectedChapter is null || Verses.Count == 0) return;

        var first = Verses[0].Number;
        var last = Verses[^1].Number;
        var start = StartVerse <= 0 ? first : Math.Clamp(StartVerse, first, last);

        var selected = new List<Verse>();
        if (EndChapter > SelectedChapter.Number && NextVerses.Count > 0)
        {
            // Plage à cheval sur deux toko : fin = début du toko suivant.
            selected.AddRange(Verses.Where(v => v.Number >= start));
            var nextLast = NextVerses[^1].Number;
            var nextEnd = EndVerse <= 0 ? nextLast : Math.Clamp(EndVerse, 1, nextLast);
            selected.AddRange(NextVerses.Where(v => v.Number <= nextEnd));
        }
        else
        {
            var end = EndVerse <= 0 ? last : Math.Clamp(EndVerse, start, last);
            selected.AddRange(Verses.Where(v => v.Number >= start && v.Number <= end));
        }

        if (selected.Count == 0) return;

        ReadingVerses = new ObservableCollection<Verse>(selected);
        ReadingReference = SelectionReference;
        OpenFullscreen();
        AddHistory(ReadingReference);
    }

    /// <summary>Andininy voalohany → on passe au choix de la fin de plage.</summary>
    [RelayCommand]
    private void SelectStartVerse(int number)
    {
        if (SelectedChapter is null || number <= 0) return;
        StartVerse = number;
        EndVerse = number;
        EndChapter = SelectedChapter.Number;
        LoadNextChapterVerses();
        BibleStep = 2;
    }

    private void LoadNextChapterVerses()
    {
        NextChapter = NextChapterAfter(SelectedChapter);
        if (NextChapter is null)
        {
            NextVerses = new ObservableCollection<Verse>();
            NextVerseNumbers = new ObservableCollection<int>();
            return;
        }

        var verses = _database.GetVerses(NextChapter.BookId, NextChapter.Number);
        NextVerses = new ObservableCollection<Verse>(verses);
        NextVerseNumbers = new ObservableCollection<int>(verses.Select(v => v.Number));
    }

    /// <summary>Andininy farany (toko misy azy) → lecture automatique.</summary>
    [RelayCommand]
    private void SelectEndVerse(int number)
    {
        if (number <= 0) return;
        EndVerse = number;
        EndChapter = SelectedChapter?.Number ?? 0;
        ReadSelection();
    }

    /// <summary>Andininy farany ao amin'ny toko manaraka → lecture automatique.</summary>
    [RelayCommand]
    private void SelectEndNextVerse(int number)
    {
        if (number <= 0 || NextChapter is null) return;
        EndVerse = number;
        EndChapter = NextChapter.Number;
        ReadSelection();
    }

    /// <summary>Retour arrière dans le choix (fin → début → toko).</summary>
    [RelayCommand]
    private void BibleBack()
    {
        if (BibleStep == 2)
        {
            EndVerse = 0;
            EndChapter = SelectedChapter?.Number ?? 0;
            BibleStep = 1;
        }
        else if (BibleStep == 1)
        {
            StartVerse = 0;
            SelectedChapter = null;
            BibleStep = 0;
        }
    }

    [RelayCommand]
    private void CloseFullscreen() => IsReaderFullscreen = false;

    [RelayCommand] private void GoHome() => CurrentPage = 0;

    [RelayCommand]
    private void GoBible()
    {
        // Comme le mobile : on arrive sur le choix des livres.
        CurrentPage = 1;
        IsBookPicker = true;
    }

    [RelayCommand] private void GoSearch() => CurrentPage = 2;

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
        BibleStep = 0;
    }

    [RelayCommand]
    private void ShowReader()
    {
        if (SelectedBook is null) return;
        IsBookPicker = false;
        BibleStep = 0;
    }

    [RelayCommand]
    private void SelectBook(Book? book)
    {
        if (book is null) return;
        BibleStep = 0;
        if (SelectedBook?.Id == book.Id)
        {
            IsBookPicker = false;
            return;
        }
        SelectedBook = book;
    }

    [RelayCommand]
    private void SelectChapter(Chapter? chapter)
    {
        if (chapter is null) return;
        SelectedChapter = chapter;
        IsBookPicker = false;
        BibleStep = 1;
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

            if (SelectedBook?.Id != book.Id) SelectedBook = book;
            var chapter = Chapters.FirstOrDefault(c => c.Number == resolved.Chapter);
            if (chapter is not null && SelectedChapter?.Number != chapter.Number)
                SelectedChapter = chapter;

            Projection.Show(resolved.Verses, reference);
            AddHistory(reference);
            BibleStep = 0;
            CurrentPage = 1;
        }
        catch (Exception ex)
        {
            Status = $"{parsed.Display} : {ex.Message}";
        }
    }

    [RelayCommand] private void OpenDailyReading() => OpenReference(DailyReference);

    [RelayCommand]
    private void OpenHistory(History? item)
    {
        if (item is not null) OpenReference(item.Reading);
    }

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

    /// <summary>Explique le toko affiché (bouton sous le texte mobile).</summary>
    [RelayCommand]
    private async Task ExplainAsync()
    {
        if (Verses.Count == 0) return;
        var passage = string.Join(" ", Verses.Select(v => v.Text.Trim()));
        await RunExplainAsync(ReaderReference, passage);
    }

    /// <summary>Explique un seul verset (menu contextuel du lecteur).</summary>
    public async Task ExplainVerseAsync(Verse verse)
    {
        await RunExplainAsync(VerseReference(verse), verse.Text.Trim());
    }

    private async Task RunExplainAsync(string reference, string passage)
    {
        AiStatus = "Miandry ny valin'ny IA…";
        AiAnswer = "";

        var answer = await _ai.ExplainAsync(
            $"Voici un passage biblique ({reference}) :\n\"{passage}\". " +
            "Donne une explication de ce passage en suivant les consignes de style, " +
            "niveau, langue et longueur de tes instructions.");

        AiAnswer = answer ?? "Tsy nahazo valiny — tsy nisy modely nandeha.";
        AiStatus = "";
    }

    private static string MalagasyMonth(int month) => month switch
    {
        1 => "Janoary", 2 => "Febroary", 3 => "Martsa", 4 => "Aprily",
        5 => "May", 6 => "Jona", 7 => "Jolay", 8 => "Aogositra",
        9 => "Septambra", 10 => "Oktobra", 11 => "Novambra", 12 => "Desambra",
        _ => ""
    };
}
