using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using BaibolyDesktop.Models;
using BaibolyDesktop.ViewModels;
using Path = Avalonia.Controls.Shapes.Path;

namespace BaibolyDesktop.Views;

public partial class MainWindow : Window
{
    /// <summary>Plages de caractères du paragraphe -> verset, pour le tap.</summary>
    private readonly List<(int Start, int Length, Verse Verse)> _verseRanges = new();

    private ProjectionWindow? _projectionWindow;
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

    public MainWindow()
    {
        InitializeComponent();

        DataContextChanged += (_, _) => AttachViewModel();
        Opened += async (_, _) =>
        {
            if (DataContext is MainViewModel vm)
                await vm.LoadAsync();
            RefreshFullscreenText();
        };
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
            or nameof(MainViewModel.FullscreenFontSize))
        {
            RefreshFullscreenText();
        }
    }

    // =====================================================
    // LECTURE : un seul paragraphe continu, comme le mobile
    // (numéro de verset en exposant coloré, pas de saut de
    // ligne par défaut entre les versets).
    // =====================================================

    /// <summary>
    /// Texte de la vue plein écran : même rendu continu que le lecteur,
    /// sans les marques ni les menus (le texte seul, comme demandé).
    /// </summary>
    private void RefreshFullscreenText()
    {
        var inlines = FullscreenText.Inlines;
        if (inlines is null) return;

        inlines.Clear();

        if (DataContext is not MainViewModel vm) return;

        var marks = vm.GetChapterMarks();
        var fontSize = vm.FullscreenFontSize;
        var position = 0;
        FullscreenText.FontSize = fontSize;
        FullscreenText.LineHeight = Math.Round(fontSize * 1.78, 1);

        var first = true;
        foreach (var verse in vm.ReadingVerses)
        {
            if (!string.IsNullOrWhiteSpace(verse.Title))
            {
                var titleText = first ? $"{verse.Title}\n" : $"\n{verse.Title}\n";
                inlines.Add(new Run(titleText)
                {
                    FontSize = Math.Round(fontSize * 0.8, 1),
                    FontStyle = FontStyle.Italic,
                    FontWeight = FontWeight.SemiBold,
                    Foreground = TitleBrush
                });
                position += titleText.Length;
            }

            var numberText = $"{verse.Number} ";
            var rangeStart = position;
            position += numberText.Length;

            inlines.Add(new Run(numberText)
            {
                FontSize = Math.Round(fontSize * 0.66, 1),
                FontWeight = FontWeight.Bold,
                Foreground = NumberBrush
            });

            var text = verse.Text.Replace("\n", " ").Replace("\r", "").Trim() + " ";
            var run = new Run(text) { FontSize = fontSize, Foreground = TextBrush };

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
            first = false;
        }
    }

    private void OnVersePressed(object? sender, PointerPressedEventArgs e)
    {
        if (DataContext is not MainViewModel vm) return;
        if (FullscreenText.TextLayout is not { } layout) return;

        var point = e.GetPosition(FullscreenText);
        var hit = layout.HitTestPoint(point);
        if (hit.TextPosition < 0) return;

        var position = hit.TextPosition;
        Verse? verse = null;
        foreach (var range in _verseRanges)
        {
            if (position >= range.Start && position < range.Start + range.Length)
            {
                verse = range.Verse;
                break;
            }
        }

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
        panel.Children.Add(MenuItem("IcoCopy", "Adikaina", () =>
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
            _ = vm.ExplainVerseAsync(verse);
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
            isFavorite ? "Esory amin'ny sarobidy" : "Sarobidy",
            () =>
            {
                vm.ToggleFavorite(verse);
                RefreshFullscreenText();
                flyout.Hide();
            }));

        return new Border
        {
            Background = Brushes.White,
            BorderBrush = new SolidColorBrush(Color.Parse("#E5E7EB")),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(14),
            Padding = new Thickness(6),
            Child = panel
        };
    }

    // =====================================================
    // PROJECTION / DIVERS
    // =====================================================

    private void OnProjectionClick(object? sender, RoutedEventArgs e)
    {
        // Déjà ouverte → on la ramène au premier plan (comportement
        // attendu sur un PC de projection en salle).
        if (_projectionWindow is { IsVisible: true })
        {
            _projectionWindow.Activate();
            return;
        }

        _projectionWindow = new ProjectionWindow(
            (DataContext as MainViewModel)?.Projection ?? new ProjectionViewModel());
        _projectionWindow.Show();
    }

    private void OnSearchKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter || DataContext is not MainViewModel vm) return;
        vm.SearchCommand.Execute(null);
        e.Handled = true;
    }

    private void OnFihiranaSearchKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter || DataContext is not MainViewModel vm) return;
        vm.Fihirana.SearchCommand.Execute(null);
        e.Handled = true;
    }

    private void OnFihiranaNumberKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter || DataContext is not MainViewModel vm) return;
        vm.Fihirana.OpenNumberCommand.Execute(null);
        e.Handled = true;
    }

    // =====================================================
    // APPAIRAGE (bouton QR de la barre haute)
    // =====================================================

    private async void OnQrClick(object? sender, RoutedEventArgs e)
    {
        var url = (DataContext as MainViewModel)?.PairingUrl ?? "";
        var dialog = new QrDialog(url);
        await dialog.ShowDialog(this);
    }

    // =====================================================
    // COPIE (Fihirana / Fanekena)
    // =====================================================

    private async void OnCopySongClick(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not MainViewModel vm) return;
        await CopyAsync(vm.Fihirana.BuildClipboardText());
        vm.Fihirana.Status = "Voadika";
    }

    private async void OnCopyCreedClick(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not MainViewModel vm) return;
        await CopyAsync(vm.Fanekena.BuildClipboardText());
        vm.Status = "Voadika";
    }

    private async Task CopyAsync(string text)
    {
        if (string.IsNullOrWhiteSpace(text)) return;
        var clipboard = TopLevel.GetTopLevel(this)?.Clipboard;
        if (clipboard is not null) await clipboard.SetTextAsync(text);
    }

    /// <summary>La carte Mofonaina de l'accueil ouvre la page complète.</summary>
    private void OnMofonainaCardPressed(object? sender, PointerPressedEventArgs e)
    {
        if (DataContext is MainViewModel vm) vm.GoMofonainaCommand.Execute(null);
    }
}
