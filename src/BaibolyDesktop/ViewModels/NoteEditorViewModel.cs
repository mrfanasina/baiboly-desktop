using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using Avalonia.Media;
using BaibolyDesktop.Data;
using BaibolyDesktop.Models;
using CommunityToolkit.Mvvm.ComponentModel;

namespace BaibolyDesktop.ViewModels;

/// <summary>Une couleur de carte proposée par l'éditeur (comme Note.CARD_COLORS).</summary>
public sealed class NoteColorOption
{
    public string Label { get; init; } = "";
    public string? Hex { get; init; }
    public string Swatch => Hex ?? "#FFFFFF";
    public bool IsDefault => Hex is null;

    public IBrush SwatchBrush
    {
        get
        {
            try { return new SolidColorBrush(Avalonia.Media.Color.Parse(Swatch)); }
            catch { return new SolidColorBrush(Avalonia.Media.Color.Parse("#FFFFFF")); }
        }
    }
}

/// <summary>Une couleur de texte proposée dans la barre de styles.</summary>
public sealed class TextColorOption
{
    public string Label { get; init; } = "";
    public string? Hex { get; init; }
    public string Swatch => Hex ?? "#24312F";
    public bool IsDefault => Hex is null;

    public IBrush SwatchBrush
    {
        get
        {
            try { return new SolidColorBrush(Avalonia.Media.Color.Parse(Swatch)); }
            catch { return new SolidColorBrush(Avalonia.Media.Color.Parse("#24312F")); }
        }
    }
}

/// <summary>
/// Éditeur de note du PC : portage de NoteEditorActivity. Le corps est
/// édité en texte simple ; les types de bloc (titre, citation, listes,
/// cases à cocher) et les styles de segment (gras, italique, souligné,
/// couleur) sont appliqués à la ligne ou à la sélection et rendus dans
/// l'aperçu. Les styles venus du mobile sont conservés tant que la ligne
/// n'est pas modifiée, et le JSON enregistré reste compatible.
/// </summary>
public partial class NoteEditorViewModel : ObservableObject
{
    private readonly NoteRepository _repository = new();
    private readonly List<RichLine> _sourceLines;
    private readonly List<string> _blocks = new();
    private readonly List<bool> _checked = new();
    private bool _syncing;

    public Note Note { get; }
    public bool IsNew => Note.Id <= 0;

    [ObservableProperty] private string _bodyText = "";
    [ObservableProperty] private string _status = "";

    public string Title => IsNew ? "Fanamarihana vaovao" : "Fanamarihana";
    public string RefLabel => Note.RefLabel;
    public bool HasRef => !string.IsNullOrWhiteSpace(Note.RefLabel);
    public string SourceLabel => Note.SourceType switch
    {
        Note.TypeVerse => "Andininy",
        Note.TypeSong => "Hira",
        Note.TypeProgram => "Fandaharana",
        _ => "Malalaka"
    };

    public ObservableCollection<NoteColorOption> Colors { get; } = new(
        new[]
        {
            new NoteColorOption { Label = "Mahazatra" },
            new NoteColorOption { Label = "Fotsy", Hex = "#FFFFFF" },
            new NoteColorOption { Label = "Mavo", Hex = "#FFF9C4" },
            new NoteColorOption { Label = "Maitso", Hex = "#C8E6C9" },
            new NoteColorOption { Label = "Manga", Hex = "#BBDEFB" },
            new NoteColorOption { Label = "Mavokely", Hex = "#F8BBD0" },
            new NoteColorOption { Label = "Volomparasy", Hex = "#D1C4E9" },
            new NoteColorOption { Label = "Oranjy", Hex = "#FFE0B2" }
        });

    /// <summary>Couleurs de texte (couleur du texte de la sélection).</summary>
    public ObservableCollection<TextColorOption> TextColors { get; } = new(
        new[]
        {
            new TextColorOption { Label = "Loko mahazatra" },
            new TextColorOption { Label = "Menatany", Hex = "#C62828" },
            new TextColorOption { Label = "Oranjy", Hex = "#A9702F" },
            new TextColorOption { Label = "Maintso", Hex = "#2E7D32" },
            new TextColorOption { Label = "Manga", Hex = "#1565C0" },
            new TextColorOption { Label = "Volomparasy", Hex = "#6A1B9A" }
        });

    [ObservableProperty] private NoteColorOption? _selectedColor;

    public bool IsPinned
    {
        get => Note.Pinned;
        set
        {
            if (Note.Pinned == value) return;
            Note.Pinned = value;
            OnPropertyChanged();
        }
    }

    public bool HasStatus => Status.Length > 0;

    partial void OnStatusChanged(string value) => OnPropertyChanged(nameof(HasStatus));

    /// <summary>Lignes courantes, pour l'aperçu (texte + blocs).</summary>
    public List<RichLine> CurrentLines { get; private set; } = new();

    public event Action? PreviewChanged;

    public NoteEditorViewModel(Note note)
    {
        Note = note;
        _sourceLines = RichTextCodec.Parse(note.BodyJson);
        foreach (var line in _sourceLines)
        {
            _blocks.Add(line.Block);
            _checked.Add(line.Checked);
        }

        _syncing = true;
        BodyText = string.Join("\n", _sourceLines.Select(l => l.Text));
        _syncing = false;

        SelectedColor = Colors.FirstOrDefault(c =>
            string.Equals(c.Hex, note.Color, StringComparison.OrdinalIgnoreCase))
            ?? Colors[0];

        RebuildCurrent();
    }

    partial void OnBodyTextChanged(string value)
    {
        if (_syncing) return;
        NormalizeBlocks();
        RebuildCurrent();
    }

    partial void OnSelectedColorChanged(NoteColorOption? value)
    {
        Note.Color = value?.Hex;
    }

    /// <summary>Aligne les tableaux de blocs et de styles sur le nombre de lignes du texte.</summary>
    private void NormalizeBlocks()
    {
        var count = 1 + BodyText.Count(c => c == '\n');
        while (_blocks.Count < count)
        {
            _blocks.Add(RichTextCodec.BlockPlain);
            _checked.Add(false);
        }
        while (_blocks.Count > count)
        {
            _blocks.RemoveAt(_blocks.Count - 1);
            _checked.RemoveAt(_checked.Count - 1);
        }

        while (_sourceLines.Count < count) _sourceLines.Add(new RichLine());
        while (_sourceLines.Count > count) _sourceLines.RemoveAt(_sourceLines.Count - 1);
    }

    /// <summary>
    /// Applique un type de bloc aux lignes touchées par la sélection.
    /// Ré-appuyer sur le même bloc revient au texte normal.
    /// </summary>
    public void SetBlock(int selectionStart, int selectionEnd, string block)
    {
        NormalizeBlocks();
        var lines = BodyText.Split('\n');
        var (from, to) = SelectedLineRange(selectionStart, selectionEnd);

        // Ligne unique déjà dans ce bloc : on l'enlève (bascule).
        var allSame = true;
        for (var i = from; i <= to; i++)
            if (_blocks[i] != block) { allSame = false; break; }

        for (var i = from; i <= to && i < lines.Length; i++)
        {
            _blocks[i] = allSame ? RichTextCodec.BlockPlain : block;
            if (block != RichTextCodec.BlockCb) _checked[i] = false;
        }

        RebuildCurrent();
    }

    /// <summary>Bascule l'état coché des lignes « case à cocher » sélectionnées.</summary>
    public void ToggleChecked(int selectionStart, int selectionEnd)
    {
        NormalizeBlocks();
        var (from, to) = SelectedLineRange(selectionStart, selectionEnd);
        var target = !_checked[from];
        for (var i = from; i <= to; i++)
        {
            if (_blocks[i] != RichTextCodec.BlockCb) continue;
            _checked[i] = target;
        }
        RebuildCurrent();
    }

    private (int From, int To) SelectedLineRange(int start, int end)
    {
        var text = BodyText;
        start = Math.Clamp(start, 0, text.Length);
        end = Math.Clamp(end, start, text.Length);

        var from = 0;
        for (var i = 0; i < start; i++)
            if (text[i] == '\n') from++;

        var to = from;
        for (var i = start; i < end; i++)
            if (text[i] == '\n') to++;

        return (from, Math.Min(to, _blocks.Count - 1));
    }

    // =========================================================
    // STYLES DE SEGMENT (gras, italique, souligné, couleur)
    // =========================================================

    /// <summary>Met ou enlève le gras sur la sélection (Ctrl+B).</summary>
    public void ToggleBold(int start, int end) => ToggleBit(start, end, 1);

    /// <summary>Met ou enlève l'italique sur la sélection (Ctrl+I).</summary>
    public void ToggleItalic(int start, int end) => ToggleBit(start, end, 2);

    /// <summary>Met ou enlève le souligné sur la sélection (Ctrl+U).</summary>
    public void ToggleUnderline(int start, int end)
    {
        var parts = SelectionParts(start, end);
        if (parts.Count == 0) return;

        var all = parts.All(p => SliceSegments(BaseSegments(p.Line), p.From, p.To).All(s => s.Underline));
        foreach (var part in parts)
            WriteSegments(part.Line,
                Rewrite(BaseSegments(part.Line), part.From, part.To, s => s.Underline = !all));
        RebuildCurrent();
    }

    /// <summary>Applique (ou retire avec null) la couleur de texte sur la sélection.</summary>
    public void ApplyTextColor(int start, int end, string? hex)
    {
        var parts = SelectionParts(start, end);
        if (parts.Count == 0) return;

        foreach (var part in parts)
            WriteSegments(part.Line,
                Rewrite(BaseSegments(part.Line), part.From, part.To, s => s.Color = hex));
        RebuildCurrent();
    }

    private void ToggleBit(int start, int end, int bit)
    {
        var parts = SelectionParts(start, end);
        if (parts.Count == 0) return;

        // Tout est déjà stylé → on retire ; sinon on ajoute partout (comme
        // le bouton gras d'une barre d'outils classique).
        var all = parts.All(p =>
            SliceSegments(BaseSegments(p.Line), p.From, p.To).All(s => (s.Style & bit) != 0));

        foreach (var part in parts)
            WriteSegments(part.Line, Rewrite(BaseSegments(part.Line), part.From, part.To,
                s => s.Style = all ? s.Style & ~bit : s.Style | bit));
        RebuildCurrent();
    }

    /// <summary>Lignes touchées par la sélection, avec le décalage dans la ligne.</summary>
    private List<(int Line, int From, int To)> SelectionParts(int start, int end)
    {
        NormalizeBlocks();
        var texts = BodyText.Split('\n');
        start = Math.Clamp(start, 0, BodyText.Length);
        end = Math.Clamp(end, start, BodyText.Length);

        var parts = new List<(int, int, int)>();
        var offset = 0;
        for (var i = 0; i < texts.Length; i++)
        {
            var lineStart = offset;
            var lineEnd = offset + texts[i].Length;
            offset = lineEnd + 1;

            var from = Math.Max(start, lineStart) - lineStart;
            var to = Math.Min(end, lineEnd) - lineStart;
            if (from < to) parts.Add((i, from, to));
        }
        return parts;
    }

    /// <summary>Segments de départ d'une ligne : styles connus si le texte n'a pas changé.</summary>
    private List<RichSegment> BaseSegments(int line)
    {
        var texts = BodyText.Split('\n');
        var text = line < texts.Length ? texts[line] : "";

        var source = line < _sourceLines.Count && _sourceLines[line].Text == text
            ? _sourceLines[line].Segments
            : null;

        if (source is null) return new List<RichSegment> { new() { Text = text } };
        return source.Select(Clone).ToList();
    }

    private void WriteSegments(int line, List<RichSegment> segments)
    {
        while (_sourceLines.Count <= line) _sourceLines.Add(new RichLine());
        _sourceLines[line] = new RichLine { Segments = segments };
    }

    /// <summary>Morceaux de segments qui tombent dans [from, to[ (copies, non découpées).</summary>
    private static List<RichSegment> SliceSegments(List<RichSegment> segments, int from, int to)
    {
        var result = new List<RichSegment>();
        var position = 0;
        foreach (var segment in segments)
        {
            var segStart = position;
            var segEnd = position + segment.Text.Length;
            position = segEnd;
            if (segEnd <= from || segStart >= to || segEnd == segStart) continue;
            result.Add(segment);
        }
        return result;
    }

    /// <summary>Applique le style à la seule plage [from, to[ en découpant les segments.</summary>
    private static List<RichSegment> Rewrite(List<RichSegment> segments, int from, int to,
        Action<RichSegment> edit)
    {
        var result = new List<RichSegment>();
        var position = 0;

        foreach (var segment in segments)
        {
            var segStart = position;
            var segEnd = position + segment.Text.Length;
            position = segEnd;

            var inside = Math.Max(segStart, from);
            var outside = Math.Min(segEnd, to);

            if (inside >= outside)
            {
                result.Add(segment);
                continue;
            }

            if (segStart < inside)
            {
                var before = Clone(segment);
                before.Text = segment.Text[..(inside - segStart)];
                result.Add(before);
            }

            var styled = Clone(segment);
            styled.Text = segment.Text[(inside - segStart)..(outside - segStart)];
            edit(styled);
            result.Add(styled);

            if (segEnd > outside)
            {
                var after = Clone(segment);
                after.Text = segment.Text[(outside - segStart)..];
                result.Add(after);
            }
        }

        return result;
    }

    private static RichSegment Clone(RichSegment segment) => new()
    {
        Text = segment.Text,
        Style = segment.Style,
        Underline = segment.Underline,
        Strike = segment.Strike,
        Color = segment.Color,
        Background = segment.Background
    };

    /// <summary>Reconstruit les lignes avec blocs + styles d'origine conservés.</summary>
    public void RebuildCurrent()
    {
        NormalizeBlocks();
        var texts = BodyText.Split('\n');
        var result = new List<RichLine>();

        for (var i = 0; i < texts.Length; i++)
        {
            var text = texts[i];
            var line = new RichLine
            {
                Block = _blocks[i],
                Checked = _checked[i]
            };

            // Ligne inchangée : on garde les segments enrichis (mobile ou
            // styles ajoutés ici). Ligne modifiée : texte simple.
            if (i < _sourceLines.Count && _sourceLines[i].Text == text)
            {
                line.Segments = _sourceLines[i].Segments;
            }
            else
            {
                line.Segments = new List<RichSegment> { new() { Text = text } };
            }
            result.Add(line);
        }

        CurrentLines = result;
        PreviewChanged?.Invoke();
    }

    public string BuildPlainText()
    {
        var json = RichTextCodec.ToJson(CurrentLines);
        var plain = RichTextCodec.ToPlainText(json);
        return string.IsNullOrWhiteSpace(Note.RefLabel)
            ? plain
            : Note.RefLabel.Trim() + " " + plain;
    }

    /// <summary>Enregistre la note et retourne vrai si tout s'est bien passé.</summary>
    public bool Save()
    {
        try
        {
            NormalizeBlocks();
            RebuildCurrent();
            Note.BodyJson = RichTextCodec.ToJson(CurrentLines);
            Note.PlainText = BuildPlainText();

            if (string.IsNullOrWhiteSpace(Note.RefLabel)) Note.RefLabel = "";
            if (Note.Id <= 0) _repository.Insert(Note);
            else _repository.Update(Note);

            Note.RefreshDisplay();
            Status = "Voatahiry.";
            return true;
        }
        catch (Exception ex)
        {
            Status = "Tsy voatahiry : " + ex.Message;
            return false;
        }
    }

    public void Delete()
    {
        if (Note.Id > 0) _repository.Delete(Note.Id);
    }
}
