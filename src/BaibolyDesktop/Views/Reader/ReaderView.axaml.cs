using System;
using System.Collections.Generic;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using BaibolyDesktop.Models;
using BaibolyDesktop.ViewModels;
using Path = Avalonia.Controls.Shapes.Path;

namespace BaibolyDesktop.Views.Reader;

/// <summary>
/// Lecteur plein écran : paragraphe continu, numéros colorés, appui sur un
/// verset pour copier / expliquer / surligner / mettre en favori.
/// </summary>
public partial class ReaderView : UserControl
{
    /// <summary>Plages de caractères du paragraphe -> verset, pour le tap.</summary>
    private readonly List<(int Start, int Length, Verse Verse)> _verseRanges = new();

    /// <summary>Runs d'un verset, pour souligner le texte touché.</summary>
    private readonly Dictionary<int, List<Run>> _verseRuns = new();

    /// <summary>Plusieurs versets peuvent rester soulignés.</summary>
    private readonly HashSet<int> _underlinedVerses = new();

    private MainViewModel? _viewModel;

    private static readonly IBrush NumberBrush = new SolidColorBrush(Color.Parse("#C40E5A"));
    private static readonly IBrush FavoriteBrush = new SolidColorBrush(Color.Parse("#8D6E00"));
    private static readonly IBrush TitleBrush = new SolidColorBrush(Color.Parse("#6B7280"));
    private static readonly IBrush TextBrush = new SolidColorBrush(Color.Parse("#1F1F1F"));

    // Teintes de surlignage du mobile (MarkService / cercle de la palette).
    private static readonly (string Key, string Hex)[] HighlightColors =
    {
        ("yellow", "#FFF59D"),
        ("green", "#C8E6C9"),
        ("blue", "#BBDEFB"),
        ("pink", "#F8BBD0")
    };

    public ReaderView()
    {
        InitializeComponent();
        DataContextChanged += (_, _) => AttachViewModel();
    }

    private void AttachViewModel()
    {
        if (_viewModel is not null)
            _viewModel.PropertyChanged -= OnViewModelPropertyChanged;

        _viewModel = DataContext as MainViewModel;

        if (_viewModel is not null)
            _viewModel.PropertyChanged += OnViewModelPropertyChanged;

        RefreshFullscreenText();
    }

    private void OnViewModelPropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(MainViewModel.ReadingVerses)
            or nameof(MainViewModel.IsReaderFullscreen)
            or nameof(MainViewModel.FullscreenFontSize)
            or nameof(MainViewModel.OneVersePerLine)
            or nameof(MainViewModel.ShowVerseNumbers))
        {
            RefreshFullscreenText();
        }
    }

    // =====================================================
    // LECTURE : un seul paragraphe continu, comme le mobile
    // =====================================================

    /// <summary>
    /// Texte de la vue plein écran : même rendu continu que le lecteur,
    /// sans les marques ni les menus (le texte seul, comme demandé).
    /// </summary>
    private void RefreshFullscreenText()
    {
        var inlines = FullscreenText.Inlines;
        if (inlines is null) return;

        ClearUnderlines();
        inlines.Clear();
        _verseRanges.Clear();
        _verseRuns.Clear();

        if (DataContext is not MainViewModel vm) return;

        var marks = vm.GetChapterMarks();
        var fontSize = vm.FullscreenFontSize;
        var showNumbers = vm.ShowVerseNumbers;
        var onePerLine = vm.OneVersePerLine;
        var position = 0;
        FullscreenText.FontSize = fontSize;
        FullscreenText.LineHeight = Math.Round(fontSize * (onePerLine ? 1.62 : 1.78), 1);

        var first = true;
        foreach (var verse in vm.ReadingVerses)
        {
            var verseRuns = new List<Run>();
            Run? titleRun = null;

            if (!string.IsNullOrWhiteSpace(verse.Title))
            {
                var titleText = first ? $"{verse.Title}\n" : $"\n{verse.Title}\n";
                titleRun = new Run(titleText)
                {
                    FontSize = Math.Round(fontSize * 0.8, 1),
                    FontStyle = FontStyle.Italic,
                    FontWeight = FontWeight.SemiBold,
                    Foreground = TitleBrush
                };
                inlines.Add(titleRun);
                verseRuns.Add(titleRun);
                position += titleText.Length;
            }

            var numberText = showNumbers ? $"{verse.Number} " : "";
            var rangeStart = position;
            position += numberText.Length;

            if (numberText.Length > 0)
            {
                var numberRun = new Run(numberText)
                {
                    FontSize = Math.Round(fontSize * 0.66, 1),
                    FontWeight = FontWeight.Bold,
                    Foreground = NumberBrush
                };
                inlines.Add(numberRun);
                verseRuns.Add(numberRun);
            }

            // Un verset par ligne (réglage mobile) ou paragraphe continu.
            var suffix = onePerLine ? "\n" : " ";
            var text = verse.Text.Replace("\n", " ").Replace("\r", "").Trim() + suffix;
            var run = new Run(text) { FontSize = fontSize, Foreground = TextBrush };
            verseRuns.Add(run);

            // Surlignage / favori, comme dans le lecteur mobile.
            if (marks.TryGetValue(verse.Number, out var mark))
            {
                if (!string.IsNullOrEmpty(mark.HighlightColor))
                {
                    var hex = HighlightColors
                        .FirstOrDefault(c => c.Key == mark.HighlightColor).Hex;
                    run.Background = new SolidColorBrush(
                        Color.Parse(string.IsNullOrEmpty(hex) ? "#FFF59D" : hex), 0.6);
                }
                if (mark.IsFavorite)
                    run.Foreground = FavoriteBrush;
            }

            inlines.Add(run);
            position += text.Length;
            _verseRanges.Add((rangeStart, position - rangeStart, verse));
            _verseRuns[verse.Number] = verseRuns;
            first = false;
        }
    }

    // =====================================================
    // SOULIGNEMENT AU CLIC / TOUCHER
    // =====================================================

    /// <summary>Ajoute le verset touché aux versets soulignés.</summary>
    private void UnderlineAt(Point point)
    {
        var verse = VerseAt(point);
        if (verse is null) return;
        if (!_verseRuns.TryGetValue(verse.Number, out var runs)) return;
        if (!_underlinedVerses.Add(verse.Number)) return;

        foreach (var run in runs)
            run.TextDecorations = Avalonia.Media.TextDecorations.Underline;
    }

    private void ClearUnderlines()
    {
        foreach (var number in _underlinedVerses)
        {
            if (!_verseRuns.TryGetValue(number, out var runs)) continue;
            foreach (var run in runs)
                run.TextDecorations = null;
        }

        _underlinedVerses.Clear();
    }

    /// <summary>Retrouve le verset sous une position du texte.</summary>
    private Verse? VerseAt(Point point)
    {
        if (FullscreenText.TextLayout is not { } layout) return null;

        var hit = layout.HitTestPoint(point);
        if (hit.TextPosition < 0) return null;

        foreach (var range in _verseRanges)
        {
            if (hit.TextPosition >= range.Start &&
                hit.TextPosition < range.Start + range.Length)
                return range.Verse;
        }

        return null;
    }

    private void OnVersePressed(object? sender, PointerPressedEventArgs e)
    {
        if (DataContext is not MainViewModel vm) return;

        // Le menu flottant et le soulignement apparaissent ensemble.
        UnderlineAt(e.GetPosition(FullscreenText));
        var verse = VerseAt(e.GetPosition(FullscreenText));
        if (verse is null) return;

        e.Handled = true;

        var reference = vm.VerseReference(verse);
        var flyout = new Flyout { Placement = PlacementMode.Pointer };
        flyout.Content = BuildVerseActions(vm, verse, reference, flyout);
        flyout.ShowAt(FullscreenText);
    }

    // =====================================================
    // OPTIONS D'UN VERSET (miroir de la barre flottante mobile)
    // =====================================================

    private Control BuildVerseActions(MainViewModel vm, Verse verse, string reference, Flyout flyout)
    {
        var panel = new StackPanel { Spacing = 2, Width = 280 };

        panel.Children.Add(new TextBlock
        {
            Text = reference,
            FontSize = 13,
            FontWeight = FontWeight.Bold,
            Foreground = NumberBrush,
            Margin = new Thickness(10, 6, 10, 8)
        });

        Button MenuItem(string icon, string label, Action onClick)
        {
            var row = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Spacing = 10
            };
            row.Children.Add(new Path
            {
                Width = 18,
                Height = 18,
                Stretch = Stretch.Uniform,
                VerticalAlignment = VerticalAlignment.Center,
                Data = this.FindResource(icon) as Geometry,
                Fill = TextBrush
            });
            row.Children.Add(new TextBlock
            {
                Text = label,
                Foreground = TextBrush,
                VerticalAlignment = VerticalAlignment.Center
            });

            var button = new Button
            {
                Classes = { "menu" },
                HorizontalContentAlignment = HorizontalAlignment.Stretch,
                Content = row
            };
            button.Click += (_, _) => onClick();
            return button;
        }

        // Copier
        panel.Children.Add(MenuItem("IcoCopy", "Adika", () =>
        {
            var clipboard = TopLevel.GetTopLevel(this)?.Clipboard;
            if (clipboard is not null)
                _ = clipboard.SetTextAsync($"{reference} — {verse.Text.Trim()}");
            vm.Status = $"Voadika : {reference}";
            flyout.Hide();
        }));

        // Expliquer avec l'IA
        panel.Children.Add(MenuItem("IcoAi", "Fanazavana IA", () =>
        {
            vm.ExplainVerse(verse);
            flyout.Hide();
        }));

        // Surligner (Manoratra)
        panel.Children.Add(new TextBlock
        {
            Text = "Manoratra",
            FontSize = 12,
            Foreground = TitleBrush,
            Margin = new Thickness(10, 8, 10, 4)
        });

        var swatches = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 8,
            Margin = new Thickness(10, 0, 10, 6)
        };

        foreach (var (key, hex) in HighlightColors)
        {
            var swatch = new Button
            {
                Width = 26,
                Height = 26,
                Padding = new Thickness(0),
                CornerRadius = new CornerRadius(13),
                Background = new SolidColorBrush(Color.Parse(hex)),
                BorderBrush = new SolidColorBrush(Color.Parse("#E0E0E0")),
                BorderThickness = new Thickness(1)
            };
            swatch.Click += (_, _) =>
            {
                vm.SetHighlight(verse, key);
                RefreshFullscreenText();
                flyout.Hide();
            };
            swatches.Children.Add(swatch);
        }

        var clear = new Button
        {
            Width = 26,
            Height = 26,
            Padding = new Thickness(3),
            CornerRadius = new CornerRadius(13),
            Background = Brushes.Transparent,
            BorderBrush = new SolidColorBrush(Color.Parse("#E5E7EB")),
            BorderThickness = new Thickness(1),
            Content = new Path
            {
                Stretch = Stretch.Uniform,
                Data = this.FindResource("IcoClose") as Geometry,
                Fill = TitleBrush,
                Width = 14,
                Height = 14
            }
        };
        clear.Click += (_, _) =>
        {
            vm.SetHighlight(verse, null);
            RefreshFullscreenText();
            flyout.Hide();
        };
        swatches.Children.Add(clear);
        panel.Children.Add(swatches);

        // Favori (Sarobidy)
        var isFavorite = vm.IsFavorite(verse);
        panel.Children.Add(MenuItem(
            isFavorite ? "IcoStarFilled" : "IcoStar",
            isFavorite ? "Esory amin'ny favoris " : "Tena tiana",
            () =>
            {
                vm.ToggleFavorite(verse);
                RefreshFullscreenText();
                flyout.Hide();
            }));

        // Le fond et la bordure viennent du FlyoutPresenter (Styles.axaml) :
        // un seul cadre, pas deux fonds superposés.
        return new Border
        {
            Background = Brushes.Transparent,
            BorderThickness = new Thickness(0),
            Padding = new Thickness(6),
            Child = panel
        };
    }
}
