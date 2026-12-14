using System.Collections.Generic;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Layout;
using Avalonia.Media;
using BaibolyDesktop.Data;

namespace BaibolyDesktop.Controls;

/// <summary>
/// Rendu d'une note enrichie (lignes + segments) dans un panneau Avalonia.
/// Reproduit les règles de RichTextCodec : titres agrandis, citation en
/// italique grisée et retrait, listes préfixées, cases à cocher.
/// </summary>
public static class NoteRichText
{
    private static readonly IBrush TextBrush = new SolidColorBrush(Color.Parse("#24312F"));
    private static readonly IBrush QuoteBrush = new SolidColorBrush(Color.Parse("#8A8A8A"));
    private static readonly IBrush AccentBrush = new SolidColorBrush(Color.Parse("#A9702F"));

    public static Control Build(IEnumerable<RichLine> lines, double fontSize = 16)
    {
        var panel = new StackPanel { Spacing = 3 };
        var olCounter = 0;

        foreach (var line in lines)
        {
            var isOl = line.Block == RichTextCodec.BlockOl;
            olCounter = isOl ? olCounter + 1 : 0;

            var prefix = line.Block switch
            {
                RichTextCodec.BlockUl => RichTextCodec.UlPrefix,
                RichTextCodec.BlockOl => olCounter + ". ",
                RichTextCodec.BlockCb => line.Checked
                    ? RichTextCodec.CbChecked
                    : RichTextCodec.CbUnchecked,
                _ => ""
            };

            var size = line.Block switch
            {
                RichTextCodec.BlockH1 => fontSize * 1.35,
                RichTextCodec.BlockH2 => fontSize * 1.18,
                _ => fontSize
            };

            var text = new TextBlock
            {
                TextWrapping = TextWrapping.Wrap,
                FontSize = size,
                Foreground = line.Block == RichTextCodec.BlockQuote ? QuoteBrush : TextBrush,
                FontWeight = line.Block is RichTextCodec.BlockH1 or RichTextCodec.BlockH2
                    ? FontWeight.Bold
                    : FontWeight.Normal,
                FontStyle = line.Block == RichTextCodec.BlockQuote
                    ? FontStyle.Italic
                    : FontStyle.Normal,
                LineHeight = size * 1.55
            };

            if (prefix.Length > 0)
                text.Inlines?.Add(new Run(prefix) { Foreground = AccentBrush });

            foreach (var segment in line.Segments)
                AddSegment(text, segment);

            var content = line.Segments.Count == 0
                ? new TextBlock { Text = "", FontSize = fontSize }
                : (Control)text;

            if (line.Block == RichTextCodec.BlockQuote)
            {
                content = new Border
                {
                    BorderBrush = new SolidColorBrush(Color.Parse("#E4DED0")),
                    BorderThickness = new Thickness(3, 0, 0, 0),
                    Padding = new Thickness(12, 2, 0, 2),
                    Margin = new Thickness(0, 2, 0, 2),
                    Child = content
                };
            }

            panel.Children.Add(content);
        }

        return panel;
    }

    private static void AddSegment(TextBlock block, RichSegment segment)
    {
        if (segment.Text.Length == 0) return;

        var run = new Run(segment.Text);

        if ((segment.Style & 1) != 0) run.FontWeight = FontWeight.Bold;
        if ((segment.Style & 2) != 0) run.FontStyle = FontStyle.Italic;
        if (segment.Underline) run.TextDecorations = TextDecorations.Underline;
        if (segment.Strike)
        {
            run.TextDecorations = run.TextDecorations is null
                ? TextDecorations.Strikethrough
                : new TextDecorationCollection(run.TextDecorations.Concat(TextDecorations.Strikethrough));
        }
        if (TryParse(segment.Color, out var foreground)) run.Foreground = foreground;
        if (TryParse(segment.Background, out var background)) run.Background = background;

        block.Inlines?.Add(run);
    }

    public static bool TryParse(string? hex, out IBrush brush)
    {
        brush = TextBrush;
        if (string.IsNullOrWhiteSpace(hex)) return false;

        try
        {
            var color = Color.Parse(hex);
            brush = new SolidColorBrush(color);
            return true;
        }
        catch
        {
            return false;
        }
    }
}
