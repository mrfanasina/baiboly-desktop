using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Media;

namespace BaibolyDesktop.Controls;

/// <summary>
/// Rendu Markdown léger pour les réponses de l'IA (équivalent Markwon côté
/// mobile, sans dépendance) : titres, listes, gras, italique, code, citations.
/// Le texte reste sélectionnable.
/// </summary>
public class MarkdownTextBlock : SelectableTextBlock
{
    public static readonly StyledProperty<string?> MarkdownProperty =
        AvaloniaProperty.Register<MarkdownTextBlock, string?>(nameof(Markdown));

    public string? Markdown
    {
        get => GetValue(MarkdownProperty);
        set => SetValue(MarkdownProperty, value);
    }

    static MarkdownTextBlock()
    {
        MarkdownProperty.Changed.AddClassHandler<MarkdownTextBlock>(
            (control, _) => control.Render());
    }

    public MarkdownTextBlock()
    {
        TextWrapping = TextWrapping.Wrap;
        TextAlignment = TextAlignment.Left;
    }

    private void Render()
    {
        if (Inlines is null) return;
        Inlines.Clear();

        var markdown = Markdown ?? "";
        if (markdown.Length == 0) return;

        var lines = markdown.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
        var inCode = false;
        var firstBlock = true;

        foreach (var raw in lines)
        {
            var line = raw.TrimEnd();

            if (line.TrimStart().StartsWith("```", StringComparison.Ordinal))
            {
                inCode = !inCode;
                continue;
            }

            if (inCode)
            {
                if (!firstBlock) AddBreak();
                AddRun(line, monospace: true, size: 13, foreground: Brush("#374151"));
                AddBreak();
                firstBlock = false;
                continue;
            }

            if (line.Length == 0)
            {
                if (!firstBlock) AddBreak();
                firstBlock = true;
                continue;
            }

            if (line.StartsWith("### ", StringComparison.Ordinal))
                AddBlock(line[4..], size: 15, weight: FontWeight.SemiBold);
            else if (line.StartsWith("## ", StringComparison.Ordinal))
                AddBlock(line[3..], size: 17, weight: FontWeight.Bold);
            else if (line.StartsWith("# ", StringComparison.Ordinal))
                AddBlock(line[2..], size: 19, weight: FontWeight.Bold);
            else if (line.StartsWith("> ", StringComparison.Ordinal))
                AddBlock(line[2..], foreground: Brush("#355C4A"), italic: true);
            else if (TryBullet(line, out var bulletText))
                AddBlock("•  " + bulletText, indent: 8);
            else if (Regex.Match(line, @"^\d+[.)]\s+") is { Success: true } numbered)
            {
                var number = Regex.Match(line, @"^\d+").Value;
                AddBlock(number + ".  " + line[numbered.Length..], indent: 8);
            }
            else
                AddBlock(line);
        }
    }

    private static bool TryBullet(string line, out string text)
    {
        var trimmed = line.TrimStart();
        if (trimmed.StartsWith("- ", StringComparison.Ordinal) ||
            trimmed.StartsWith("* ", StringComparison.Ordinal) ||
            trimmed.StartsWith("+ ", StringComparison.Ordinal))
        {
            text = trimmed[2..];
            return true;
        }
        text = "";
        return false;
    }

    private static readonly Regex InlinePattern = new(
        @"(\*\*[^*]+\*\*|\*[^*]+\*|`[^`]+`|\[[^\]]+\]\([^)]+\))",
        RegexOptions.Compiled);

    private static readonly IBrush DefaultBrush = Brush("#24312F");
    private static readonly IBrush LinkBrush = Brush("#1D6B8C");

    private void AddBlock(string text, double size = 14, FontWeight? weight = null,
                          bool italic = false, IBrush? foreground = null, double indent = 0)
    {
        if (indent > 0)
            Inlines!.Add(new Run(new string(' ', (int)Math.Round(indent / 4d))) { FontSize = size });

        foreach (var part in InlinePattern.Split(text))
        {
            if (part.Length == 0) continue;

            if (part.StartsWith("**", StringComparison.Ordinal) && part.EndsWith("**", StringComparison.Ordinal))
                AddRun(part[2..^2], size, weight ?? FontWeight.Bold);
            else if (part.StartsWith('`') && part.EndsWith('`') && part.Length > 1)
                AddRun(part[1..^1], size: size - 1, monospace: true, foreground: Brush("#7A4E1D"));
            else if (part.StartsWith('*') && part.EndsWith('*') && part.Length > 1)
                AddRun(part[1..^1], size, weight, italic: true);
            else if (part.StartsWith('[') && part.Contains("]("))
            {
                var close = part.IndexOf("](", StringComparison.Ordinal);
                AddRun(part[1..close], size, weight, foreground: LinkBrush);
            }
            else
                AddRun(part, size, weight, italic: italic, foreground: foreground);
        }

        AddBreak();
    }

    private void AddRun(string text, double size = 14, FontWeight? weight = null,
                        bool italic = false, bool monospace = false, IBrush? foreground = null)
    {
        Inlines!.Add(new Run(text)
        {
            FontSize = size,
            FontWeight = weight ?? FontWeight.Normal,
            FontStyle = italic ? FontStyle.Italic : FontStyle.Normal,
            FontFamily = monospace
                ? new FontFamily("Consolas, DejaVu Sans Mono, monospace")
                : new FontFamily("Inter, Segoe UI, sans-serif"),
            Foreground = foreground ?? DefaultBrush
        });
    }

    private void AddBreak() => Inlines!.Add(new LineBreak());

    private static SolidColorBrush Brush(string hex) => new(Color.Parse(hex));
}
