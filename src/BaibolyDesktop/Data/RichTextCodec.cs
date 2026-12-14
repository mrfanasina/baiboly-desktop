using System.Text;
using System.Text.Json;

namespace BaibolyDesktop.Data;

/// <summary>Un morceau de texte avec son format (gras, italique…).</summary>
public sealed class RichSegment
{
    public string Text { get; set; } = "";

    /// <summary>Même valeur que StyleSpan côté Android : 1 = gras, 2 = italique, 3 = les deux.</summary>
    public int Style { get; set; }

    public bool Underline { get; set; }
    public bool Strike { get; set; }
    public string? Color { get; set; }
    public string? Background { get; set; }
}

/// <summary>Une ligne de la note avec son type de bloc.</summary>
public sealed class RichLine
{
    public string Block { get; set; } = RichTextCodec.BlockPlain;
    public bool Checked { get; set; }
    public List<RichSegment> Segments { get; set; } = new();

    public string Text => string.Concat(Segments.Select(s => s.Text));
}

/// <summary>
/// Portage de com.fa.baiboly.data.notes.richtext.RichTextCodec.
///
/// Le JSON produit et lu ici est EXACTEMENT celui du mobile :
/// <code>
/// { "version": 1,
///   "lines": [ { "block": "plain|h1|h2|quote|ul|ol|cb",
///                "checked": true,
///                "segs": [ { "t": "texte", "st": 1, "u": 1, "s": 1,
///                            "c": "#RRGGBB", "bg": "#AARRGGBB" } ] } ] }
/// </code>
/// Une note écrite sur le PC reste donc lisible sur le téléphone, et
/// inversement (les styles de segment créés sur mobile sont conservés tant
/// que la ligne n'est pas modifiée).
/// </summary>
public static class RichTextCodec
{
    public const string BlockPlain = "plain";
    public const string BlockH1 = "h1";
    public const string BlockH2 = "h2";
    public const string BlockQuote = "quote";
    public const string BlockUl = "ul";
    public const string BlockOl = "ol";
    public const string BlockCb = "cb";

    public const string UlPrefix = "• ";
    public const string CbUnchecked = "☐ ";
    public const string CbChecked = "☑ ";

    private static readonly string[] KnownBlocks =
    {
        BlockPlain, BlockH1, BlockH2, BlockQuote, BlockUl, BlockOl, BlockCb
    };

    public static bool IsKnownBlock(string? block) =>
        block is not null && KnownBlocks.Contains(block);

    // =========================================================
    // LECTURE
    // =========================================================

    /// <summary>Décode le JSON en lignes ; tout JSON invalide retombe sur le texte brut.</summary>
    public static List<RichLine> Parse(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return new List<RichLine> { new() };

        try
        {
            using var document = JsonDocument.Parse(json);
            if (!document.RootElement.TryGetProperty("lines", out var lines)
                || lines.ValueKind != JsonValueKind.Array)
                return PlainLines(json);

            var result = new List<RichLine>();
            foreach (var item in lines.EnumerateArray())
            {
                if (item.ValueKind != JsonValueKind.Object) continue;

                var block = item.TryGetProperty("block", out var b) && b.ValueKind == JsonValueKind.String
                    ? b.GetString() ?? BlockPlain
                    : BlockPlain;
                if (!IsKnownBlock(block)) block = BlockPlain;

                var line = new RichLine
                {
                    Block = block,
                    Checked = item.TryGetProperty("checked", out var ch)
                              && ch.ValueKind is JsonValueKind.True
                };

                if (item.TryGetProperty("segs", out var segs) && segs.ValueKind == JsonValueKind.Array)
                {
                    foreach (var seg in segs.EnumerateArray())
                    {
                        if (seg.ValueKind != JsonValueKind.Object) continue;
                        line.Segments.Add(new RichSegment
                        {
                            Text = seg.TryGetProperty("t", out var t) && t.ValueKind == JsonValueKind.String
                                ? t.GetString() ?? ""
                                : "",
                            Style = Int(seg, "st"),
                            Underline = Int(seg, "u") != 0,
                            Strike = Int(seg, "s") != 0,
                            Color = Text(seg, "c"),
                            Background = Text(seg, "bg")
                        });
                    }
                }

                if (line.Segments.Count == 0) line.Segments.Add(new RichSegment());
                result.Add(line);
            }

            if (result.Count == 0) result.Add(new RichLine());
            return result;
        }
        catch
        {
            return PlainLines(json);
        }
    }

    private static int Int(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.Number
        && value.TryGetInt32(out var number) ? number : 0;

    private static string? Text(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString() : null;

    /// <summary>Texte non-JSON (ancienne note ou fichier abîmé) : une ligne par saut.</summary>
    public static List<RichLine> PlainLines(string? text)
    {
        var normalized = (text ?? "").Replace("\r\n", "\n").Replace('\r', '\n');
        return normalized.Split('\n')
            .Select(part => new RichLine
            {
                Segments = new List<RichSegment> { new() { Text = part } }
            })
            .ToList();
    }

    // =========================================================
    // ÉCRITURE
    // =========================================================

    public static string ToJson(IEnumerable<RichLine> lines)
    {
        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream))
        {
            writer.WriteStartObject();
            writer.WriteNumber("version", 1);
            writer.WriteStartArray("lines");
            foreach (var line in lines)
            {
                writer.WriteStartObject();
                writer.WriteString("block", line.Block);
                if (line.Block == BlockCb) writer.WriteBoolean("checked", line.Checked);

                writer.WriteStartArray("segs");
                if (line.Segments.Count == 0)
                {
                    writer.WriteStartObject();
                    writer.WriteString("t", "");
                    writer.WriteEndObject();
                }
                else
                {
                    foreach (var segment in line.Segments)
                    {
                        writer.WriteStartObject();
                        writer.WriteString("t", segment.Text);
                        if (segment.Style != 0) writer.WriteNumber("st", segment.Style);
                        if (segment.Underline) writer.WriteNumber("u", 1);
                        if (segment.Strike) writer.WriteNumber("s", 1);
                        if (!string.IsNullOrEmpty(segment.Color)) writer.WriteString("c", segment.Color);
                        if (!string.IsNullOrEmpty(segment.Background)) writer.WriteString("bg", segment.Background);
                        writer.WriteEndObject();
                    }
                }
                writer.WriteEndArray();
                writer.WriteEndObject();
            }
            writer.WriteEndArray();
            writer.WriteEndObject();
        }
        return Encoding.UTF8.GetString(stream.ToArray());
    }

    /// <summary>Corps initial d'une note attachée : la lecture citée + une ligne vide.</summary>
    public static string EncodeQuotedStart(string? quote)
    {
        var lines = new List<RichLine>();
        if (!string.IsNullOrWhiteSpace(quote))
        {
            lines.Add(new RichLine
            {
                Block = BlockQuote,
                Segments = new List<RichSegment>
                {
                    new() { Text = quote.Trim(), Style = 2 }
                }
            });
        }
        lines.Add(new RichLine());
        return ToJson(lines);
    }

    /// <summary>Encode un texte simple (une ligne par paragraphe).</summary>
    public static string EncodePlain(string? text) => ToJson(PlainLines(text));

    // =========================================================
    // APERÇUS
    // =========================================================

    /// <summary>Titre + extrait, même règle que titleAndSnippet côté mobile.</summary>
    public static (string Title, string Snippet) TitleAndSnippet(string? json, bool hasRef)
    {
        var outTitle = "";
        var outSnippet = "";
        var lines = Parse(json);
        var found = 0;

        for (var i = 0; i < lines.Count && found < 2; i++)
        {
            var line = lines[i];
            var isTitle = line.Block is BlockH1 or BlockH2;

            // La citation d'ouverture d'une note attachée n'est pas un titre.
            if (i == 0 && hasRef && !isTitle && line.Block == BlockQuote) continue;

            var text = line.Text.Trim();
            if (text.Length == 0) continue;

            if (found == 0) outTitle = text;
            else outSnippet = text;
            found++;
        }
        return (outTitle, outSnippet);
    }

    /// <summary>Texte brut complet (sans préfixes visuels) : copie, recherche.</summary>
    public static string ToPlainText(string? json)
    {
        var builder = new StringBuilder();
        var olCounter = 0;

        foreach (var line in Parse(json))
        {
            var isOl = line.Block == BlockOl;
            olCounter = isOl ? olCounter + 1 : 0;

            if (line.Block == BlockUl) builder.Append(UlPrefix);
            else if (isOl) builder.Append(olCounter).Append(". ");
            else if (line.Block == BlockCb) builder.Append(line.Checked ? CbChecked : CbUnchecked);

            builder.Append(line.Text).Append('\n');
        }

        var text = builder.ToString().Trim();
        while (text.Contains("\n\n\n")) text = text.Replace("\n\n\n", "\n\n");
        return text;
    }
}
