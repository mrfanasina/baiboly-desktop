using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Avalonia;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using BaibolyDesktop.Models;
using BaibolyDesktop.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace BaibolyDesktop.ViewModels;

/// <summary>Couleur proposée dans le panneau de projection.</summary>
public sealed record ProjectionColorOption(string Label, string Value)
{
    public IBrush Brush => ProjectionBrushes.Parse(Value);
}

/// <summary>Fond proposé : couleur unie ou image du dossier images/.</summary>
public sealed record ProjectionBackdropOption(string Label, string ColorValue, string? ImageFile)
{
    public IBrush Brush => ProjectionBrushes.Parse(ColorValue);
}

/// <summary>Animation proposée entre deux diapositives.</summary>
public sealed record ProjectionTransitionOption(string Label, string Value);

/// <summary>Taille de texte proposée, avec le nombre de lignes maximum par
/// diapositive (comme les tailles d'un PowerPoint : 100 pt = 4 lignes).</summary>
public sealed record ProjectionSizePreset(string Label, double Size, int MaxLines);

/// <summary>Une ligne prête à afficher dans la fenêtre de projection, avec
/// exactement le style calculé pour le PowerPoint généré.</summary>
public sealed record ProjectionLineView(
    string Text,
    double FontSize,
    double LineHeight,
    FontWeight FontWeight,
    IBrush Foreground,
    FontFamily FontFamily,
    TextAlignment Alignment,
    TextDecorationCollection? Decorations);

/// <summary>Vignette d'une diapositive dans la feuille du présentateur :
/// numéro, texte, référence, et le fond (couleur ou image) de la diapositive.</summary>
public sealed record SlideCardView(
    int Number,
    string Text,
    string Reference,
    IBrush BackgroundBrush,
    Bitmap? BackgroundBitmap,
    bool HasBackgroundImage,
    IBrush TextBrush,
    bool IsCurrent);

internal static class ProjectionBrushes
{
    public static IBrush Parse(string? value, string fallback = "#FFFFFF")
    {
        try { return new SolidColorBrush(Color.Parse(string.IsNullOrWhiteSpace(value) ? fallback : value)); }
        catch { return new SolidColorBrush(Color.Parse(fallback)); }
    }
}

/// <summary>
/// Le « cortex » de la projection : une liste de diapositives (deck) et
/// l'index courant. Deux modes partagent le même affichage :
///   - lecture : un verset ou un hira seulement ;
///   - culte   : tous les items d'un programme (Fandaharana / Litorjia).
/// Chaque diapositive peut surcharger la taille, la police, la couleur et le
/// fond ; le style global est mémorisé dans settings.json.
/// </summary>
public partial class ProjectionViewModel : ObservableObject
{
    public const string ModeLecture = "lecture";
    public const string ModeCulte = "culte";

    private const string ResourcePrefix = "avares://BaibolyDesktop/images/";

    private readonly AppSettings _settings;
    private readonly Dictionary<string, Bitmap> _bitmaps = new(StringComparer.OrdinalIgnoreCase);
    private readonly List<ProjectionSlide> _slides = new();

    private int _slideIndex = -1;
    private bool _syncing;

    private string _fontFamilyName = "Georgia";
    private double _fontSize = 60;
    private bool _isBold = true;
    private bool _showReference = true;
    private ProjectionColorOption? _textColor;
    private ProjectionBackdropOption? _backdrop;
    private ProjectionTransitionOption? _transition;
    private ProjectionSizePreset? _sizePreset;
    private bool _animateText;
    private bool _separators;
    private ProjectionColorOption? _titleColor;
    private double _titleSize = 120;
    private double _imageVeil = 65;
    private int _maxLines = 4;

    public ProjectionStyle Style { get; }

    public ProjectionViewModel(AppSettings? settings = null)
    {
        _settings = settings ?? SettingsService.Load();
        Style = new ProjectionStyle
        {
            FontFamily = string.IsNullOrWhiteSpace(_settings.ProjectionFontFamily)
                ? "Georgia" : _settings.ProjectionFontFamily,
            FontSize = Math.Clamp(_settings.ProjectionFontSize, 20, 150),
            TextColor = _settings.ProjectionTextColor,
            BackgroundColor = _settings.ProjectionBackgroundColor,
            BackgroundImage = _settings.ProjectionBackgroundImage ?? "",
            Bold = _settings.ProjectionBold,
            TitleSize = Math.Clamp(_settings.ProjectionTitleSize, 30, 220),
            ShowReference = _settings.ProjectionShowReference,
            Transition = string.IsNullOrWhiteSpace(_settings.ProjectionTransition)
                ? "fade" : _settings.ProjectionTransition,
            AnimateText = _settings.ProjectionAnimateText,
            TitleColor = string.IsNullOrWhiteSpace(_settings.ProjectionTitleColor)
                ? "#C40E5A" : _settings.ProjectionTitleColor,
            ImageVeil = Math.Clamp(_settings.ProjectionImageVeil, 0, 100),
            Separators = _settings.ProjectionSeparators,
            MaxLinesPerSlide = Math.Clamp(_settings.ProjectionMaxLines, 0, 12)
        };

        _fontFamilyName = Style.FontFamily;
        _fontSize = Style.FontSize;
        _isBold = Style.Bold;
        _showReference = Style.ShowReference;
        _textColor = FindColor(Style.TextColor);
        _backdrop = FindBackdrop(Style.BackgroundColor, Style.BackgroundImage);
        _transition = FindTransition(Style.Transition);
        _sizePreset = FindSizePreset(Style.FontSize, Style.MaxLinesPerSlide);
        _animateText = Style.AnimateText;
        _separators = Style.Separators;
        _titleColor = FindColor(Style.TitleColor);
        _titleSize = Style.TitleSize;
        _imageVeil = Style.ImageVeil;
        _maxLines = Style.MaxLinesPerSlide <= 0 ? 4 : Math.Clamp(Style.MaxLinesPerSlide, 2, 8);
    }

    /// <summary>Nombre de lignes réellement utilisé pour découper les diapositives.</summary>
    public int DeckMaxLines =>
        Style.MaxLinesPerSlide <= 0 ? 4 : Math.Clamp(Style.MaxLinesPerSlide, 2, 8);

    public static IReadOnlyList<int> MaxLinesChoices { get; } = new[] { 3, 4, 5, 6, 7, 8 };

    // =====================================================
    // CHOIX PROPOSÉS À L'INTERFACE
    // =====================================================

    public static IReadOnlyList<string> FontChoices { get; } = new[]
    {
        "Georgia", "Arial", "Times New Roman", "Verdana", "Trebuchet MS", "Inter"
    };

    public static IReadOnlyList<ProjectionColorOption> TextColorChoices { get; } = new[]
    {
        new ProjectionColorOption("Noir", "#1F1F1F"),
        new ProjectionColorOption("Accent", "#C40E5A"),
        new ProjectionColorOption("Blanc", "#FFFFFF"),
        new ProjectionColorOption("Crème", "#F4EFE4"),
        new ProjectionColorOption("Or", "#E9A15B"),
        new ProjectionColorOption("Vert", "#2E7D32"),
        new ProjectionColorOption("Bordeaux", "#9B1C4A"),
        new ProjectionColorOption("Bleu", "#1D4ED8"),
        new ProjectionColorOption("Gris", "#6B7280")
    };

    public static IReadOnlyList<ProjectionSizePreset> SizePresets { get; } = new[]
    {
        new ProjectionSizePreset("Petite (48 pt · 6 lignes)", 48, 6),
        new ProjectionSizePreset("Moyenne (72 pt · 5 lignes)", 72, 5),
        new ProjectionSizePreset("Grande (100 pt · 4 lignes)", 100, 4),
        new ProjectionSizePreset("Très grande (120 pt · 3 lignes)", 120, 3)
    };

    public static IReadOnlyList<ProjectionTransitionOption> TransitionChoices { get; } = new[]
    {
        new ProjectionTransitionOption("Fondu", "fade"),
        new ProjectionTransitionOption("Glissement", "push"),
        new ProjectionTransitionOption("Balayage", "wipe"),
        new ProjectionTransitionOption("Cercle", "circle"),
        new ProjectionTransitionOption("Zoom", "zoom"),
        new ProjectionTransitionOption("Aucune", "none")
    };

    public static IReadOnlyList<ProjectionBackdropOption> BackdropChoices { get; } = BuildBackdrops();

    private static IReadOnlyList<ProjectionBackdropOption> BuildBackdrops()
    {
        var list = new List<ProjectionBackdropOption>
        {
            new("Blanc", "#FFFFFF", null),
            new("Noir", "#101418", null),
            new("Vert profond", "#24312F", null),
            new("Crème", "#F4EFE4", null),
            new("Bleu nuit", "#12243A", null),
            new("Bordeaux", "#3B1220", null)
        };
        foreach (var image in BackgroundCatalog.All)
            list.Add(new ProjectionBackdropOption("Image · " + image.Label, "#101418", image.FileName));
        return list;
    }

    // =====================================================
    // ÉTAT AFFICHÉ
    // =====================================================

    [ObservableProperty] private string _reference = "";
    [ObservableProperty] private string _text = "";
    [ObservableProperty] private string _verseTitle = "";
    [ObservableProperty] private string _deckTitle = "";
    [ObservableProperty] private string _mode = ModeLecture;

    partial void OnModeChanged(string value)
    {
        OnPropertyChanged(nameof(IsCulteMode));
        OnPropertyChanged(nameof(IsLectureMode));
        OnPropertyChanged(nameof(ModeLabel));
    }

    partial void OnDeckTitleChanged(string value) => OnPropertyChanged(nameof(SuggestedFileName));

    public bool IsCulteMode => Mode == ModeCulte;
    public bool IsLectureMode => !IsCulteMode;
    public string ModeLabel => IsCulteMode ? "Mode culte" : "Mode lecture";

    public ProjectionSlide? CurrentSlide =>
        _slideIndex >= 0 && _slideIndex < _slides.Count ? _slides[_slideIndex] : null;

    public IReadOnlyList<ProjectionSlide> Slides => _slides;

    /// <summary>Diapositives prêtes pour les vignettes du présentateur
    /// (avec l'image ou la couleur de fond de chacune).</summary>
    public IReadOnlyList<SlideCardView> SlideCards
    {
        get
        {
            var list = new List<SlideCardView>(_slides.Count);
            for (var i = 0; i < _slides.Count; i++)
            {
                var slide = _slides[i];
                var bitmap = BitmapFor(Style.EffectiveImage(slide));
                list.Add(new SlideCardView(
                    slide.Number,
                    slide.Text,
                    slide.Reference,
                    ProjectionBrushes.Parse(Style.EffectiveBackground(slide), "#FFFFFF"),
                    bitmap,
                    bitmap is not null,
                    ProjectionBrushes.Parse(Style.EffectiveColor(slide), "#1F1F1F"),
                    i == _slideIndex));
            }
            return list;
        }
    }

    public bool HasSlides => _slides.Count > 0;
    public bool CanExport => _slides.Count > 0;
    public int SlideCount => _slides.Count;

    public string PositionLabel =>
        _slides.Count == 0 ? "Tsy misy" : $"{_slideIndex + 1} / {_slides.Count}";

    public bool HasPrevious => _slideIndex > 0;
    public bool HasNext => _slideIndex >= 0 && _slideIndex < _slides.Count - 1;
    public bool IsTitleSlide => CurrentSlide?.IsTitleOnly == true;

    // =====================================================
    // STYLE (global + surcharges par diapositive)
    // =====================================================

    public double FontSize
    {
        get => _fontSize;
        set
        {
            var size = Math.Clamp(Math.Round(value), 20, 150);
            if (Math.Abs(size - _fontSize) < 0.01) return;
            _fontSize = size;
            OnPropertyChanged();

            // Un réglage manuel (A−/A+) sort des préréglages : la liste se vide.
            var preset = FindSizePreset(size, Style.MaxLinesPerSlide);
            if (!Equals(preset, _sizePreset))
            {
                _sizePreset = preset;
                OnPropertyChanged(nameof(SizePreset));
            }

            if (_syncing) return;
            if (CurrentSlide is { } slide) slide.FontSize = size;
            else { Style.FontSize = size; SaveStyle(); }
            NotifyCurrentLayout();
        }
    }

    public string FontFamilyName
    {
        get => _fontFamilyName;
        set
        {
            if (string.IsNullOrWhiteSpace(value) || value == _fontFamilyName) return;
            _fontFamilyName = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(TextFontFamily));

            if (_syncing) return;
            if (CurrentSlide is { } slide) slide.FontFamily = value;
            else { Style.FontFamily = value; SaveStyle(); }
            NotifyCurrentLayout();
        }
    }

    public FontFamily TextFontFamily
    {
        get
        {
            try { return new FontFamily(FontFamilyName); }
            catch { return FontFamily.Default; }
        }
    }

    public bool IsBold
    {
        get => _isBold;
        set
        {
            if (value == _isBold) return;
            _isBold = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(TextFontWeight));

            if (_syncing) return;
            if (CurrentSlide is { } slide) slide.Bold = value;
            else { Style.Bold = value; SaveStyle(); }
            NotifyCurrentLayout();
        }
    }

    public FontWeight TextFontWeight => IsBold ? FontWeight.SemiBold : FontWeight.Normal;

    public ProjectionColorOption? TextColor
    {
        get => _textColor;
        set
        {
            if (value is null || value.Value == _textColor?.Value) return;
            _textColor = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(TextBrush));
            OnPropertyChanged(nameof(TextPlateBrush));

            if (_syncing) return;
            if (CurrentSlide is { } slide) slide.TextColor = value.Value;
            else { Style.TextColor = value.Value; SaveStyle(); }
            NotifyCurrentLayout();
        }
    }

    public IBrush TextBrush => ProjectionBrushes.Parse(
        Style.EffectiveColor(CurrentSlide), "#1F1F1F");

    public ProjectionBackdropOption? Backdrop
    {
        get => _backdrop;
        set
        {
            if (value is null || value == _backdrop) return;
            _backdrop = value;
            OnPropertyChanged();
            NotifyBackground();

            if (_syncing) return;
            if (CurrentSlide is { } slide)
            {
                slide.BackgroundColor = value.ColorValue;
                slide.BackgroundImage = value.ImageFile ?? "";
            }
            else
            {
                Style.BackgroundColor = value.ColorValue;
                Style.BackgroundImage = value.ImageFile ?? "";
                SaveStyle();
            }
        }
    }

    /// <summary>Taille du texte pour tout le deck (préréglage PowerPoint) :
    /// elle fixe aussi le nombre de lignes maximum par diapositive. Les boutons
    /// A− / A+ restent disponibles pour agrandir ou réduire après.</summary>
    public ProjectionSizePreset? SizePreset
    {
        get => _sizePreset;
        set
        {
            if (value is null || value == _sizePreset) return;
            _sizePreset = value;
            OnPropertyChanged();

            if (_syncing) return;
            _fontSize = value.Size;
            OnPropertyChanged(nameof(FontSize));
            Style.FontSize = value.Size;
            Style.MaxLinesPerSlide = value.MaxLines;
            _maxLines = value.MaxLines;
            OnPropertyChanged(nameof(MaxLines));
            SaveStyle();
            RepaginateDeck(clearSlideSizes: true);
        }
    }

    /// <summary>Couleur des titres et séparateurs (projection et PowerPoint).</summary>
    public ProjectionColorOption? TitleColor
    {
        get => _titleColor;
        set
        {
            if (value is null || value.Value == _titleColor?.Value) return;
            _titleColor = value;
            OnPropertyChanged();
            if (_syncing) return;
            Style.TitleColor = value.Value;
            SaveStyle();
            NotifyCurrentLayout();
        }
    }

    /// <summary>Taille des grands titres (projection et PowerPoint).</summary>
    public double TitleSize
    {
        get => _titleSize;
        set
        {
            var size = Math.Clamp(Math.Round(value), 30, 220);
            if (Math.Abs(size - _titleSize) < 0.01) return;
            _titleSize = size;
            OnPropertyChanged();
            if (_syncing) return;
            Style.TitleSize = size;
            SaveStyle();
            NotifyCurrentLayout();
        }
    }

    /// <summary>Voile de lisibilité sur l'image de fond (0–100 %).</summary>
    public double ImageVeil
    {
        get => _imageVeil;
        set
        {
            var veil = Math.Clamp(Math.Round(value), 0, 100);
            if (Math.Abs(veil - _imageVeil) < 0.01) return;
            _imageVeil = veil;
            OnPropertyChanged();
            OnPropertyChanged(nameof(VeilOpacity));
            if (_syncing) return;
            Style.ImageVeil = (int)veil;
            SaveStyle();
        }
    }

    /// <summary>Opacité (0–1) de la couche voile sur l'image de fond.</summary>
    public double VeilOpacity => ImageVeil / 100.0;

    /// <summary>Lignes maximum par diapositive, réglable à la main.</summary>
    public int MaxLines
    {
        get => _maxLines;
        set
        {
            var lines = Math.Clamp(value, 2, 8);
            if (lines == _maxLines) return;
            _maxLines = lines;
            OnPropertyChanged();
            if (_syncing) return;
            Style.MaxLinesPerSlide = lines;
            SaveStyle();
            RepaginateDeck(clearSlideSizes: false);
        }
    }

    /// <summary>Texte de la diapositive courante, modifiable à la main.</summary>
    public string SlideText
    {
        get => CurrentSlide?.Text ?? "";
        set
        {
            if (CurrentSlide is not { } slide || slide.Text == value) return;
            slide.Text = value ?? "";
            OnPropertyChanged();
            NotifyCurrentLayout();
            OnPropertyChanged(nameof(SlideCards));
        }
    }

    /// <summary>Rend le style de la diapositive courante à toutes les diapositives.</summary>
    [RelayCommand]
    public void ApplyStyleToAll()
    {
        if (_slides.Count == 0) return;
        var current = CurrentSlide;
        var size = Style.EffectiveSize(current);
        var font = Style.EffectiveFont(current);
        var color = Style.EffectiveColor(current);
        var bg = Style.EffectiveBackground(current);
        var image = Style.EffectiveImage(current);
        var bold = Style.EffectiveBold(current);
        var transition = Style.EffectiveTransition(current);

        Style.FontSize = size;
        Style.FontFamily = font;
        Style.TextColor = color;
        Style.BackgroundColor = bg;
        Style.BackgroundImage = image;
        Style.Bold = bold;
        Style.Transition = transition;
        foreach (var slide in _slides)
        {
            if (slide.IsTitleOnly) continue;
            slide.FontSize = size;
            slide.FontFamily = font;
            slide.TextColor = color;
            slide.BackgroundColor = bg;
            slide.BackgroundImage = image;
            slide.Bold = bold;
            slide.Transition = transition;
        }
        _syncing = true;
        try
        {
            _fontSize = size;
            _fontFamilyName = font;
            _textColor = FindColor(color);
            _backdrop = FindBackdrop(bg, image);
            _isBold = bold;
            _transition = FindTransition(transition);
            _sizePreset = FindSizePreset(Style.FontSize, Style.MaxLinesPerSlide);
        }
        finally { _syncing = false; }
        SaveStyle();
        ApplyCurrent();
        Status = "Nampiharina amin'ny diapositive rehetra ny style.";
        OnPropertyChanged(nameof(Status));
    }

    /// <summary>Retire toutes les surcharges des diapositives.</summary>
    [RelayCommand]
    public void ResetAllOverrides()
    {
        foreach (var slide in _slides) slide.ClearOverrides();
        ApplyCurrent();
        Status = "Noesorina ny fanovana isam-diapositive.";
        OnPropertyChanged(nameof(Status));
    }

    [ObservableProperty] private string _status = "";
    public bool HasStatus => Status.Length > 0;
    partial void OnStatusChanged(string value) => OnPropertyChanged(nameof(HasStatus));

    /// <summary>Animation de la diapositive courante (surcharge possible).</summary>
    public ProjectionTransitionOption? Transition
    {
        get => _transition;
        set
        {
            if (value is null || value.Value == _transition?.Value) return;
            _transition = value;
            OnPropertyChanged();

            if (_syncing) return;
            // Réglage global : il s'applique à tout le deck et au PowerPoint.
            Style.Transition = value.Value;
            SaveStyle();
        }
    }

    /// <summary>Texte animé (fondu au clic) dans le PowerPoint généré.</summary>
    public bool AnimateText
    {
        get => _animateText;
        set
        {
            if (value == _animateText) return;
            _animateText = value;
            OnPropertyChanged();
            if (_syncing) return;
            Style.AnimateText = value;
            SaveStyle();
        }
    }

    /// <summary>Diapositive séparateur avant chaque étape d'un programme.</summary>
    public bool Separators
    {
        get => _separators;
        set
        {
            if (value == _separators) return;
            _separators = value;
            OnPropertyChanged();
            if (_syncing) return;
            Style.Separators = value;
            SaveStyle();
        }
    }

    public IBrush BackgroundBrush => ProjectionBrushes.Parse(
        Style.EffectiveBackground(CurrentSlide), "#FFFFFF");

    public Bitmap? BackgroundBitmap => BitmapFor(Style.EffectiveImage(CurrentSlide));
    public bool HasBackgroundImage => BackgroundBitmap is not null;

    // =====================================================
    // MISE EN PAGE EXACTE (identique au PowerPoint généré)
    // =====================================================

    public SlideTextLayout? CurrentLayout =>
        CurrentSlide is { } slide ? SlideTypography.Build(slide, Style) : null;

    public double SlideBoxWidth => CurrentLayout?.BoxWidth ?? 960;
    public double SlideBoxHeight => CurrentLayout?.BoxHeight ?? 540;

    public Thickness CurrentBoxMargin
    {
        get
        {
            var layout = CurrentLayout;
            if (layout is null) return new Thickness(0);
            return new Thickness(
                layout.BoxX,
                layout.BoxY,
                Math.Max(0, 960 - layout.BoxX - layout.BoxWidth),
                Math.Max(0, 540 - layout.BoxY - layout.BoxHeight));
        }
    }

    public IReadOnlyList<ProjectionLineView> CurrentLines
    {
        get
        {
            var layout = CurrentLayout;
            if (layout is null) return Array.Empty<ProjectionLineView>();

            FontFamily family;
            try { family = new FontFamily(layout.FontFamily); }
            catch { family = FontFamily.Default; }

            var lineHeightFactor = 1.2 * (layout.SpacingPercent / 100000.0);
            var lines = new List<ProjectionLineView>(layout.Lines.Count);
            foreach (var line in layout.Lines)
            {
                lines.Add(new ProjectionLineView(
                    line.Text,
                    line.Size,
                    Math.Round(line.Size * lineHeightFactor, 2),
                    line.Bold ? FontWeight.Bold : FontWeight.Normal,
                    ProjectionBrushes.Parse("#" + line.Color, "#141414"),
                    family,
                    layout.Centered ? TextAlignment.Center : TextAlignment.Left,
                    line.Underline ? TextDecorations.Underline : null));
            }
            return lines;
        }
    }

    /// <summary>Plaque derrière le texte quand une photo sert de fond, pour
    /// rester lisible quelle que soit la couleur choisie.</summary>
    public IBrush? TextPlateBrush => HasBackgroundImage
        ? ProjectionColor.IsLight(Style.EffectiveColor(CurrentSlide))
            ? ProjectionBrushes.Parse("#99000000")
            : ProjectionBrushes.Parse("#D9FFFFFF")
        : null;

    public bool ShowReference
    {
        get => _showReference;
        set
        {
            if (value == _showReference) return;
            _showReference = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(ReferenceVisible));
            if (_syncing) return;
            Style.ShowReference = value;
            SaveStyle();
        }
    }

    public string SuggestedFileName
    {
        get
        {
            var baseName = string.IsNullOrWhiteSpace(DeckTitle) ? "Baiboly" : DeckTitle;
            var safe = string.Join("_", baseName.Split(
                Path.GetInvalidFileNameChars(), StringSplitOptions.RemoveEmptyEntries)).Trim();
            if (safe.Length == 0) safe = "Baiboly";
            if (safe.Length > 60) safe = safe[..60];
            return $"{safe}_{DateTime.Now:yyyy-MM-dd_HHmm}.pptx";
        }
    }

    [RelayCommand] public void IncreaseFont() => FontSize += 4;
    [RelayCommand] public void DecreaseFont() => FontSize -= 4;

    // =====================================================
    // SAUT DIRECT (contrôleur de projection)
    // =====================================================

    /// <summary>Index courant (0-based), pour la liste du contrôleur.</summary>
    public int CurrentIndex => _slideIndex;

    /// <summary>Numéro saisi dans le contrôleur (1-based).</summary>
    [ObservableProperty] private int _jumpIndex = 1;

    [RelayCommand]
    private void Jump() => Select(JumpIndex - 1);

    [RelayCommand] public void First() => Select(0);
    [RelayCommand] public void Last() => Select(_slides.Count - 1);

    /// <summary>Re-découpe tout de suite le deck affiché (taille ou lignes changées).</summary>
    private void RepaginateDeck(bool clearSlideSizes)
    {
        if (_slides.Count == 0) return;
        if (clearSlideSizes)
        {
            foreach (var slide in _slides)
                if (slide.Paginated && !slide.IsTitleOnly)
                    slide.FontSize = null;
        }

        var currentNumber = _slideIndex;
        var packed = ProjectionDeckBuilder.Repaginate(_slides, DeckMaxLines);
        _slides.Clear();
        _slides.AddRange(packed);
        for (var i = 0; i < _slides.Count; i++) _slides[i].Number = i + 1;
        _slideIndex = _slides.Count == 0 ? -1 : Math.Clamp(currentNumber, 0, _slides.Count - 1);
        NotifyDeck();
        ApplyCurrent();
    }

    /// <summary>Rend à la diapositive courante le style global.</summary>
    [RelayCommand]
    public void ResetCurrentStyle()
    {
        if (CurrentSlide is not { } slide) return;
        slide.ClearOverrides();
        ApplyCurrent();
    }

    // =====================================================
    // CONTENU
    // =====================================================

    public void LoadDeck(string title, IEnumerable<ProjectionSlide> slides, string mode)
    {
        _slides.Clear();
        foreach (var slide in slides.Where(s =>
                     !string.IsNullOrWhiteSpace(s.Text) || !string.IsNullOrWhiteSpace(s.Reference)))
        {
            // « 4 lignes max par diapositive » : un texte trop long est coupé
            // en plusieurs diapositives de la même famille.
            _slides.AddRange(SplitToMaxLines(slide));
        }

        for (var i = 0; i < _slides.Count; i++) _slides[i].Number = i + 1;

        DeckTitle = title ?? "";
        _slideIndex = _slides.Count > 0 ? 0 : -1;
        Mode = mode;

        NotifyDeck();
        ApplyCurrent();
    }

    /// <summary>Projette une lecture (un verset ou une plage).</summary>
    public void Show(IEnumerable<Verse> verses, string reference, string? background = null)
    {
        if (background is not null)
        {
            Style.BackgroundColor = background;
            Style.BackgroundImage = "";
        }
        LoadDeck(reference, ProjectionDeckBuilder.FromVerses(verses, reference, DeckMaxLines), ModeLecture);
    }

    /// <summary>Projette un hira entier (refrain + couplets).</summary>
    public void ShowSong(Song song, IEnumerable<SongVerse> verses) =>
        LoadDeck($"{song.Category.ToUpperInvariant()} {song.Number}",
            ProjectionDeckBuilder.FromSong(song, verses, null, DeckMaxLines), ModeLecture);

    public void ShowCreed(Creed creed) =>
        LoadDeck(creed.DisplayName, ProjectionDeckBuilder.FromCreed(creed, DeckMaxLines), ModeLecture);

    public void ShowText(string reference, string text, string title = "") =>
        LoadDeck(reference, new[]
        {
            new ProjectionSlide
            {
                Kind = ProjectionSlide.KindText,
                Reference = reference,
                Title = title,
                Text = text
            }
        }, ModeLecture);

    [RelayCommand]
    public void Next()
    {
        if (_slideIndex < _slides.Count - 1)
        {
            _slideIndex++;
            ApplyCurrent();
        }
    }

    [RelayCommand]
    public void Previous()
    {
        if (_slideIndex > 0)
        {
            _slideIndex--;
            ApplyCurrent();
        }
    }

    /// <summary>Diapositive n (0-based), reçue de la fenêtre ou du mobile.</summary>
    public void Select(int slideIndex)
    {
        if (slideIndex >= 0 && slideIndex < _slides.Count)
        {
            _slideIndex = slideIndex;
            ApplyCurrent();
        }
    }

    /// <summary>Éteint l'affichage, sans perdre le deck ni la position.</summary>
    [RelayCommand]
    public void Blank()
    {
        Text = "";
        VerseTitle = "";
        Reference = "";
    }

    // =====================================================
    // POWERPOINT
    // =====================================================

    public bool ExportPowerPoint(string path, out string error)
    {
        if (_slides.Count == 0)
        {
            error = "Tsy misy votoaty hovadika.";
            return false;
        }

        try
        {
            PptxWriter.Write(path, _slides, Style);
            error = "";
            return true;
        }
        catch (Exception ex)
        {
            error = ex.Message;
            return false;
        }
    }

    // =====================================================
    // MISE À JOUR DE L'AFFICHAGE
    // =====================================================

    private void ApplyCurrent()
    {
        var slide = CurrentSlide;

        Reference = slide?.Reference ?? "";
        Text = slide?.Text ?? "";
        VerseTitle = slide?.Title ?? "";

        SyncStyleFromSlide(slide);
        NotifyBackground();
        NotifyCurrentLayout();
        NotifyDeck();
        OnPropertyChanged(nameof(PositionLabel));
        OnPropertyChanged(nameof(HasPrevious));
        OnPropertyChanged(nameof(HasNext));
        OnPropertyChanged(nameof(IsTitleSlide));
        OnPropertyChanged(nameof(CurrentSlide));
        OnPropertyChanged(nameof(ReferenceVisible));
        OnPropertyChanged(nameof(SlideText));
        OnPropertyChanged(nameof(CurrentIndex));
        OnPropertyChanged(nameof(SlideCards));
        if (_slideIndex >= 0) JumpIndex = _slideIndex + 1;
    }

    public bool ReferenceVisible =>
        ShowReference && Reference.Length > 0 && CurrentSlide?.IsTitleOnly != true;

    private void SyncStyleFromSlide(ProjectionSlide? slide)
    {
        _syncing = true;
        try
        {
            _fontSize = Style.EffectiveSize(slide);
            OnPropertyChanged(nameof(FontSize));

            _fontFamilyName = Style.EffectiveFont(slide);
            OnPropertyChanged(nameof(FontFamilyName));
            OnPropertyChanged(nameof(TextFontFamily));

            _isBold = Style.EffectiveBold(slide);
            OnPropertyChanged(nameof(IsBold));
            OnPropertyChanged(nameof(TextFontWeight));

            _textColor = FindColor(Style.EffectiveColor(slide));
            OnPropertyChanged(nameof(TextColor));
            OnPropertyChanged(nameof(TextBrush));

            _backdrop = FindBackdrop(Style.EffectiveBackground(slide), Style.EffectiveImage(slide));
            OnPropertyChanged(nameof(Backdrop));

            _transition = FindTransition(Style.EffectiveTransition(slide));
            OnPropertyChanged(nameof(Transition));

            _sizePreset = FindSizePreset(Style.FontSize, Style.MaxLinesPerSlide);
            OnPropertyChanged(nameof(SizePreset));
        }
        finally
        {
            _syncing = false;
        }
    }

    private void NotifyDeck()
    {
        OnPropertyChanged(nameof(HasSlides));
        OnPropertyChanged(nameof(SlideCount));
        OnPropertyChanged(nameof(CanExport));
        OnPropertyChanged(nameof(PositionLabel));
        OnPropertyChanged(nameof(SuggestedFileName));
        OnPropertyChanged(nameof(Slides));
        OnPropertyChanged(nameof(SlideCards));
        OnPropertyChanged(nameof(CurrentIndex));
    }

    private void NotifyBackground()
    {
        OnPropertyChanged(nameof(BackgroundBrush));
        OnPropertyChanged(nameof(BackgroundBitmap));
        OnPropertyChanged(nameof(HasBackgroundImage));
        OnPropertyChanged(nameof(TextPlateBrush));
        OnPropertyChanged(nameof(VeilOpacity));
        OnPropertyChanged(nameof(SlideCards));
    }

    private void NotifyCurrentLayout()
    {
        OnPropertyChanged(nameof(CurrentLayout));
        OnPropertyChanged(nameof(CurrentLines));
        OnPropertyChanged(nameof(CurrentBoxMargin));
        OnPropertyChanged(nameof(SlideBoxWidth));
        OnPropertyChanged(nameof(SlideBoxHeight));
    }

    private void SaveStyle()
    {
        _settings.ProjectionFontFamily = Style.FontFamily;
        _settings.ProjectionFontSize = Style.FontSize;
        _settings.ProjectionTextColor = Style.TextColor;
        _settings.ProjectionBackgroundColor = Style.BackgroundColor;
        _settings.ProjectionBackgroundImage = Style.BackgroundImage;
        _settings.ProjectionBold = Style.Bold;
        _settings.ProjectionTitleSize = Style.TitleSize;
        _settings.ProjectionShowReference = Style.ShowReference;
        _settings.ProjectionTransition = Style.Transition;
        _settings.ProjectionAnimateText = Style.AnimateText;
        _settings.ProjectionTitleColor = Style.TitleColor;
        _settings.ProjectionImageVeil = Style.ImageVeil;
        _settings.ProjectionSeparators = Style.Separators;
        _settings.ProjectionMaxLines = Style.MaxLinesPerSlide;
        SettingsService.Save(_settings);
    }

    private static ProjectionColorOption FindColor(string? value)
    {
        var match = TextColorChoices.FirstOrDefault(o =>
            string.Equals(o.Value, value, StringComparison.OrdinalIgnoreCase));
        return match ?? new ProjectionColorOption(string.IsNullOrWhiteSpace(value) ? "Noir" : value, value ?? "#1F1F1F");
    }

    /// <summary>Découpe le texte en lignes puis en diapositives de
    /// <see cref="ProjectionStyle.MaxLinesPerSlide"/> lignes au plus.</summary>
    private IEnumerable<ProjectionSlide> SplitToMaxLines(ProjectionSlide slide)
    {
        var maxLines = Style.MaxLinesPerSlide;
        if (slide.Paginated || slide.IsTitleOnly ||
            maxLines <= 0 || string.IsNullOrWhiteSpace(slide.Text))
        {
            yield return slide;
            yield break;
        }

        var size = Math.Max(20, Style.EffectiveSize(slide));
        // Largeur utile de la zone de texte (12,3 in) divisée par la largeur
        // moyenne d'un caractère (≈ 0,5 em) : nombre de caractères par ligne.
        var charsPerLine = Math.Max(8, (int)Math.Round(1700 / size));
        var lines = WrapLines(slide.Text, charsPerLine);
        if (lines.Count <= maxLines)
        {
            yield return slide;
            yield break;
        }

        for (var start = 0; start < lines.Count; start += maxLines)
        {
            var chunk = string.Join("\n", lines.Skip(start).Take(maxLines));
            yield return new ProjectionSlide
            {
                Kind = slide.Kind,
                Reference = slide.Reference,
                Title = slide.Title,
                Text = chunk,
                FontSize = slide.FontSize,
                FontFamily = slide.FontFamily,
                TextColor = slide.TextColor,
                BackgroundColor = slide.BackgroundColor,
                BackgroundImage = slide.BackgroundImage,
                Bold = slide.Bold,
                Transition = slide.Transition
            };
        }
    }

    private static List<string> WrapLines(string text, int charsPerLine)
    {
        var lines = new List<string>();
        var current = new System.Text.StringBuilder();

        foreach (var word in text
                     .Replace("\r\n", "\n").Replace('\r', '\n')
                     .Split(new[] { ' ', '\t', '\n' }, StringSplitOptions.RemoveEmptyEntries))
        {
            if (current.Length > 0 && current.Length + word.Length + 1 > charsPerLine)
            {
                lines.Add(current.ToString());
                current.Clear();
            }
            if (current.Length > 0) current.Append(' ');
            current.Append(word);
        }
        if (current.Length > 0) lines.Add(current.ToString());
        return lines;
    }

    /// <summary>Préréglage exact, ou null si la taille a été changée à la main.</summary>
    private static ProjectionSizePreset? FindSizePreset(double size, int maxLines) =>
        SizePresets.FirstOrDefault(p =>
            Math.Abs(p.Size - size) < 0.5 && p.MaxLines == maxLines);

    private static ProjectionTransitionOption FindTransition(string? value)
    {
        var match = TransitionChoices.FirstOrDefault(o =>
            string.Equals(o.Value, value, StringComparison.OrdinalIgnoreCase));
        return match ?? TransitionChoices[0];
    }

    private static ProjectionBackdropOption FindBackdrop(string? color, string? image)
    {
        if (!string.IsNullOrWhiteSpace(image))
        {
            var match = BackdropChoices.FirstOrDefault(o =>
                string.Equals(o.ImageFile, image, StringComparison.OrdinalIgnoreCase));
            if (match is not null) return match;
        }

        var byColor = BackdropChoices.FirstOrDefault(o =>
            o.ImageFile is null &&
            string.Equals(o.ColorValue, color, StringComparison.OrdinalIgnoreCase));
        return byColor ?? BackdropChoices[0];
    }

    private Bitmap? BitmapFor(string? fileName)
    {
        if (string.IsNullOrWhiteSpace(fileName)) return null;
        if (_bitmaps.TryGetValue(fileName, out var cached)) return cached;

        try
        {
            using var source = AssetLoader.Open(new Uri(ResourcePrefix + fileName));
            var bitmap = new Bitmap(source);
            _bitmaps[fileName] = bitmap;
            return bitmap;
        }
        catch
        {
            return null;
        }
    }
}
