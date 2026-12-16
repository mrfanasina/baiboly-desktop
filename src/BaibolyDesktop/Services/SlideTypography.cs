using BaibolyDesktop.Models;

namespace BaibolyDesktop.Services;

/// <summary>Une ligne de texte d'une diapositive, avec son style exact.</summary>
public sealed record SlideLineSpec(
    string Text, double Size, bool Bold, string Color, bool Underline = false);

/// <summary>
/// Mise en page exacte d'une diapositive (unité : point, diapositive 960 × 540).
/// Partagée par le PowerPoint généré et la fenêtre de projection pour que les
/// deux affichent strictement la même chose.
/// </summary>
public sealed record SlideTextLayout(
    IReadOnlyList<SlideLineSpec> Lines,
    string FontFamily,
    bool Centered,
    int SpacingPercent,
    double BoxX,
    double BoxY,
    double BoxWidth,
    double BoxHeight);

/// <summary>
/// Calcule les lignes, tailles et positions d'une diapositive, calquées sur le
/// PowerPoint de référence : texte Aptos 96–115 pt sur 4 lignes maximum,
/// titres Book Antiqua, « HIRA » en 166 pt.
/// </summary>
public static class SlideTypography
{
    public const string ContentFont = "Aptos";
    public const string TitleFont = "Book Antiqua";
    private const double TextBoxUsableWidthPt = 945; // 13,23 in moins une petite marge

    public static SlideTextLayout Build(ProjectionSlide slide, ProjectionStyle style)
    {
        var raw = string.IsNullOrEmpty(slide.Text)
            ? new[] { "" }
            : slide.Text.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');

        if (slide.Kind == ProjectionSlide.KindSongTitle)
        {
            // « HIRA » en 166 pt, la référence en 138 pt, centrés.
            var lines = new List<SlideLineSpec>();
            for (var i = 0; i < raw.Length; i++)
            {
                if (raw[i].Length == 0) continue;
                var baseSize = i == 0 ? 166.0 : 138.0;
                var size = ProjectionDeckBuilder.FitSizeToWidth(
                    raw[i], baseSize, true, TextBoxUsableWidthPt);
                lines.Add(new SlideLineSpec(raw[i], size, true, "000000"));
            }
            if (lines.Count == 0) lines.Add(new SlideLineSpec("", 166, true, "000000"));
            return new SlideTextLayout(lines, TitleFont, true, 100000,
                3.6, 0, 959.76, 532.8);
        }

        if (slide.Kind == ProjectionSlide.KindReadingTitle)
        {
            var baseSize = slide.FontSize ?? ProjectionDeckBuilder.MaxBodySize;
            var lines = raw.Where(l => l.Length > 0).Select(line =>
            {
                var size = ProjectionDeckBuilder.FitSizeToWidth(
                    line, baseSize, true, TextBoxUsableWidthPt);
                return new SlideLineSpec(line, size, true, "262626");
            }).ToList();
            if (lines.Count == 0) lines.Add(new SlideLineSpec("", baseSize, true, "262626"));
            return new SlideTextLayout(lines, TitleFont, true, 100000,
                0, 28.8, 959.76, 482.4);
        }

        if (slide.Kind == ProjectionSlide.KindTitle)
        {
            var isRecap = raw.Length > 0 &&
                raw[0].Trim().Equals("VAKITENY", StringComparison.OrdinalIgnoreCase);
            var accent = HexColor(style.TitleColor, "9D0B48");
            var titleSize = style.TitleSize > 0 ? style.TitleSize : 120;
            var baseSize = slide.FontSize ?? (isRecap ? Math.Min(96, titleSize) : titleSize);
            var lines = new List<SlideLineSpec>();
            for (var i = 0; i < raw.Length; i++)
            {
                var line = raw[i];
                if (line.Length == 0) continue;
                if (isRecap && i == 0)
                {
                    lines.Add(new SlideLineSpec(line, Math.Min(66, baseSize), true, accent, true));
                    continue;
                }
                var size = ProjectionDeckBuilder.FitSizeToWidth(
                    line, isRecap ? Math.Min(96, baseSize) : baseSize, true, TextBoxUsableWidthPt);
                lines.Add(new SlideLineSpec(line, size, true, accent));
            }
            if (lines.Count == 0) lines.Add(new SlideLineSpec("", baseSize, true, accent));
            return new SlideTextLayout(lines, TitleFont, true, 100000,
                0, 28.8, 959.76, 482.4);
        }

        // Texte courant : versets, chants, credo, texte libre.
        var isSong = slide.Kind == ProjectionSlide.KindSong;
        var isText = slide.Kind == ProjectionSlide.KindText;
        var centered = isSong || isText;
        var font = string.IsNullOrWhiteSpace(slide.FontFamily) ? ContentFont : slide.FontFamily!;
        var color = HexColor(slide.TextColor, "141414");
        var bold = slide.Bold ?? false;
        var spacing = slide.Kind is ProjectionSlide.KindVerse or ProjectionSlide.KindCreed
            ? 90000 : 100000;

        // Sans taille propre : 96–115 pt par défaut (grand modèle), sauf si
        // un préréglage de taille est choisi dans le panneau.
        var bodySize = slide.FontSize ??
            (style.MaxLinesPerSlide > 0
                ? Math.Max(20, style.EffectiveSize(slide))
                : Math.Max(96, style.EffectiveSize(slide)));
        var bodyText = raw.Where(l => l.Length > 0).ToList();
        if (bodyText.Count == 0) bodyText.Add("");

        // Jamais plus que la hauteur de la zone : 4 lignes énormes tiennent
        // avec un interligne de 90 % (lectures, credo) ou 100 % (chants).
        var usableHeightPt = 520.0;
        var lineFactor = 1.2 * (spacing / 100000.0);
        var maxByHeight = usableHeightPt / (bodyText.Count * lineFactor);
        if (bodySize > maxByHeight) bodySize = Math.Max(20, maxByHeight);

        var bodyLines = bodyText.Select(line =>
        {
            var size = ProjectionDeckBuilder.FitSizeToWidth(
                line, bodySize, bold, TextBoxUsableWidthPt);
            return new SlideLineSpec(line, size, bold, color);
        }).ToList();

        return new SlideTextLayout(bodyLines, font, centered, spacing,
            3.6, 7.2, 952.8, 525.6);
    }

    private static string HexColor(string? value, string fallback)
    {
        var raw = (value ?? "").Trim().TrimStart('#');
        if (raw.Length == 8) raw = raw[2..];
        if (raw.Length != 6 || !raw.All(Uri.IsHexDigit)) return fallback;
        return raw.ToUpperInvariant();
    }
}
