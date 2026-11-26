using Avalonia.Media;
using BaibolyDesktop.Models;

namespace BaibolyDesktop.ViewModels;

/// <summary>Une ligne prête à afficher dans la fenêtre Solfa.</summary>
public sealed class SolfaLineItem
{
    public string Number { get; init; } = "";
    public string Text { get; init; } = "";
    public IBrush Foreground { get; init; } = Brushes.Black;
    public FontWeight FontWeight { get; init; } = FontWeight.Normal;
    public FontStyle FontStyle { get; init; } = FontStyle.Normal;
}

/// <summary>Les lignes d'une page de partition.</summary>
public sealed class SolfaPageGroup
{
    public string Header { get; init; } = "";
    public List<SolfaLineItem> Lines { get; init; } = new();
}

/// <summary>
/// Contenu de la fenêtre Solfa : en-tête du hira + lignes regroupées par page.
/// Les couleurs reprennent celles du lecteur de notes web (notation bleue,
/// paroles sombres, marques ocre).
/// </summary>
public class SolfaViewModel
{
    private static readonly IBrush NotationBrush = new SolidColorBrush(Color.Parse("#1F2A8A"));
    private static readonly IBrush LyricBrush = new SolidColorBrush(Color.Parse("#24312F"));
    private static readonly IBrush MarkBrush = new SolidColorBrush(Color.Parse("#8A6100"));
    private static readonly IBrush MixedBrush = new SolidColorBrush(Color.Parse("#4A4A55"));

    public string Heading { get; }
    public string Title { get; }
    public string Subtitle { get; }
    public string Meta { get; }
    public string Summary { get; }
    public List<SolfaPageGroup> Pages { get; }

    public SolfaViewModel(Song song, string authors, SolfaSheet sheet)
    {
        Heading = $"{song.Category.ToUpperInvariant()} {song.Number}";
        Title = song.DisplayTitle;
        Subtitle = string.IsNullOrWhiteSpace(authors) ? "" : authors;

        var meta = new[] { sheet.KeySig, sheet.TimeSig, sheet.Tempo }
            .Where(v => !string.IsNullOrWhiteSpace(v));
        Meta = string.Join(" · ", meta);
        Summary = $"{sheet.Pages} page{(sheet.Pages > 1 ? "s" : "")} · " +
                  $"{sheet.NoteCount} élément{(sheet.NoteCount > 1 ? "s" : "")}";

        Pages = sheet.Lines
            .GroupBy(line => line.Page)
            .Select(group => new SolfaPageGroup
            {
                Header = sheet.Pages > 1 ? $"Page {group.Key} / {sheet.Pages}" : $"Page {group.Key}",
                Lines = group.Select(ToItem).ToList()
            })
            .ToList();
    }

    private static SolfaLineItem ToItem(SolfaLine line) => new()
    {
        Number = line.Number.ToString(),
        Text = line.Text,
        Foreground = line.Kind switch
        {
            "solfa" => NotationBrush,
            "lyric" => LyricBrush,
            "mark" => MarkBrush,
            _ => MixedBrush
        },
        FontWeight = line.IsNotation ? FontWeight.SemiBold : FontWeight.Normal,
        FontStyle = line.IsLyric ? FontStyle.Italic : FontStyle.Normal
    };
}
