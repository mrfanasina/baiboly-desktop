using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using BaibolyDesktop.Data;
using BaibolyDesktop.Models;
using BaibolyDesktop.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace BaibolyDesktop.ViewModels;

/// <summary>Programme proposé dans le panneau de projection (mode culte).</summary>
public sealed record ProjectionSourceOption(string Label, string Kind, string Id);

/// <summary>
/// Bloc Projection (écran secondaire), export PowerPoint et bloc Marques
/// (surlignage/favori).
/// </summary>
public partial class MainViewModel
{
    /// <summary>Demande d'enregistrement d'un PowerPoint (gérée par la fenêtre).</summary>
    public event Action? PowerPointRequested;

    /// <summary>Demande d'ouverture du petit contrôleur de projection.</summary>
    public event Action? ProjectionControllerRequested;

    [RelayCommand]
    private void OpenProjectionController() => ProjectionControllerRequested?.Invoke();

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

    /// <summary>Projette exactement la plage choisie dans l'onglet Baiboly.</summary>
    [RelayCommand]
    private void ProjectSelection()
    {
        var selected = GetSelectionVerses();
        if (selected.Count == 0) return;

        Projection.Show(selected, SelectionReference);
        AddHistory(SelectionReference);
    }

    /// <summary>Projette un seul verset (le texte entier, sans troncature).</summary>
    [RelayCommand]
    private void ShowVerse(Verse? verse)
    {
        if (verse is null || SelectedBook is null || SelectedChapter is null) return;
        Projection.Show(new[] { verse }, ReaderReference);
        AddHistory(VerseReference(verse));
    }

    /// <summary>Mode lecture : projette un hira seulement (couplets + refrain).</summary>
    [RelayCommand]
    private void ProjectSong(Song? song)
    {
        if (song is null) return;
        var verses = _worship.GetSongVerses(song.Id);
        var label = $"{song.Category.ToUpperInvariant()} {song.Number}";
        ProjectDeck(label, ProjectionDeckBuilder.FromSong(song, verses, null,
                Projection.DeckMaxLines),
            ProjectionViewModel.ModeLecture);
    }

    /// <summary>Mode lecture : projette un fanekem-pinoana seulement.</summary>
    [RelayCommand]
    private void ProjectCreed(Creed? creed)
    {
        if (creed is null) return;
        ProjectDeck(creed.DisplayName, ProjectionDeckBuilder.FromCreed(creed,
                Projection.DeckMaxLines),
            ProjectionViewModel.ModeLecture);
    }

    // =====================================================
    // MODE CULTE : programme Fandaharana / Litorjia
    // =====================================================

    [ObservableProperty] private ObservableCollection<ProjectionSourceOption> _projectionPrograms = new();
    [ObservableProperty] private ProjectionSourceOption? _selectedProjectionSource;

    /// <summary>Recharge la liste des programmes proposés pour le mode culte.</summary>
    public void EnsureProjectionSources()
    {
        var options = new List<ProjectionSourceOption>();

        // Un module indisponible ne doit pas cacher les programmes de l'autre.
        try
        {
            foreach (var program in new LitorjiaRepository().GetAllPrograms())
            {
                var label = string.IsNullOrWhiteSpace(program.DateLabel)
                    ? $"Fandaharana · {program.Title}"
                    : $"Fandaharana · {program.Title} ({program.DateLabel})";
                options.Add(new ProjectionSourceOption(label, "litorjia", program.Id));
            }
        }
        catch (Exception ex)
        {
            Status = $"Fandaharana : {ex.Message}";
        }

        try
        {
            foreach (var program in new FandaharanaRepository().GetAllPrograms())
            {
                var label = string.IsNullOrWhiteSpace(program.DateLabel)
                    ? $"Gabarit tsotra · {program.Name}"
                    : $"Gabarit tsotra · {program.Name} ({program.DateLabel})";
                options.Add(new ProjectionSourceOption(label, "fandaharana", program.Id.ToString()));
            }
        }
        catch (Exception ex)
        {
            Status = $"Gabarit tsotra : {ex.Message}";
        }

        ProjectionPrograms = new ObservableCollection<ProjectionSourceOption>(options);
        if (SelectedProjectionSource is null && options.Count > 0)
            SelectedProjectionSource = options[0];
    }

    /// <summary>Projette le programme choisi dans le panneau (mode culte).</summary>
    [RelayCommand]
    private void ProjectCulteProgram()
    {
        if (SelectedProjectionSource is null) EnsureProjectionSources();
        var source = SelectedProjectionSource;
        if (source is null)
        {
            Status = "Tsy misy fandaharana azo projetée.";
            return;
        }

        if (source.Kind == "litorjia")
        {
            LitProgram? program = null;
            try { program = new LitorjiaRepository().GetProgram(source.Id); }
            catch (Exception ex) { Status = ex.Message; }
            if (program is not null) ProjectLitProgram(program);
            return;
        }

        WorshipProgram? worship = null;
        try
        {
            worship = new FandaharanaRepository().GetAllPrograms()
                .FirstOrDefault(p => p.Id.ToString() == source.Id);
        }
        catch (Exception ex) { Status = ex.Message; }

        if (worship is not null) ProjectWorshipProgram(worship);
        else Status = "Tsy hita ny fandaharana.";
    }

    /// <summary>Mode culte : projette un programme Litorjia (arbre complet).</summary>
    [RelayCommand]
    private void ProjectLitProgram(LitProgram? program)
    {
        if (program is null) return;

        var full = program;
        if (full.Root is null)
        {
            try { full = new LitorjiaRepository().GetProgram(program.Id) ?? program; }
            catch { }
        }

        ProjectDeck(full.Title,
            ProjectionDeckBuilder.FromLitProgram(full, _database, _worship,
                Projection.DeckMaxLines),
            ProjectionViewModel.ModeCulte);
    }

    /// <summary>Mode culte : projette un programme Fandaharana.</summary>
    [RelayCommand]
    private void ProjectWorshipProgram(WorshipProgram? program)
    {
        if (program is null) return;

        List<ProgramItem> items;
        try { items = new FandaharanaRepository().GetItems(program.Id); }
        catch { items = program.Items; }

        ProjectDeck(program.Name,
            ProjectionDeckBuilder.FromWorshipProgram(program, items, _database, _worship,
                Projection.Separators, Projection.DeckMaxLines),
            ProjectionViewModel.ModeCulte);
    }

    // =====================================================
    // POWERPOINT
    // =====================================================

    /// <summary>Enregistre le deck affiché en .pptx (choix du fichier par la fenêtre).</summary>
    [RelayCommand]
    private void ExportPowerPoint() => PowerPointRequested?.Invoke();

    [RelayCommand]
    private void PowerPointSong(Song? song)
    {
        ProjectSong(song);
        if (Projection.CanExport) PowerPointRequested?.Invoke();
    }

    [RelayCommand]
    private void PowerPointLitProgram(LitProgram? program)
    {
        ProjectLitProgram(program);
        if (Projection.CanExport) PowerPointRequested?.Invoke();
    }

    [RelayCommand]
    private void PowerPointWorshipProgram(WorshipProgram? program)
    {
        ProjectWorshipProgram(program);
        if (Projection.CanExport) PowerPointRequested?.Invoke();
    }

    // =====================================================
    // OUTILS
    // =====================================================

    private bool ProjectDeck(string title, List<ProjectionSlide> slides, string mode)
    {
        if (slides.Count == 0)
        {
            Status = $"Tsy misy votoaty azo projetée : {title}";
            return false;
        }

        Projection.LoadDeck(title, slides, mode);
        ProjectionPanelOpen = true;
        Status = $"{Projection.ModeLabel} : {title} · {slides.Count} diapositive(s)";
        return true;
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
            case "first": Projection.First(); break;
            case "last": Projection.Last(); break;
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
}
