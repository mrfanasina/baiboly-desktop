using System.Globalization;
using System.Text.RegularExpressions;
using AngleSharp.Dom;
using AngleSharp.Html.Parser;
using BaibolyDesktop.Data;
using BaibolyDesktop.Models;

namespace BaibolyDesktop.Services;

/// <summary>
/// Portage de com.fa.baiboly.data.scraper.MofonainaScraper (jsoup → AngleSharp).
/// Extrait le contenu de la méditation quotidienne depuis la page article
/// de https://www.fjkm.mg, avec EXACTEMENT les mêmes sélecteurs et les
/// mêmes règles de repli que côté mobile.
/// </summary>
public class MofonainaScraper
{
    private readonly HtmlParser _parser = new();

    public MofonainaData Scrape(string html)
    {
        var data = new MofonainaData();
        var doc = _parser.ParseDocument(html);

        var content = doc.QuerySelector("div.post-content");
        if (content is null) return data;

        // =========================
        // DATE
        // =========================
        var dateEl = content.QuerySelector("h5");
        if (dateEl is not null) data.Date = Text(dateEl);

        // =========================
        // TITRE
        // =========================
        var titleEl = content.QuerySelector("h2");
        if (titleEl is not null) data.Title = Text(titleEl);

        // =========================
        // LITURGIE ("Sal.117 / Hira 357 / Vavaka / …")
        // =========================
        var liturgyEl = content.QuerySelector("p em");
        if (liturgyEl is not null)
        {
            var parts = Text(liturgyEl).Split('/');

            // Étapes telles qu'affichées par le site, pour l'aperçu de l'accueil.
            data.Liturgy = parts
                .Select(p => Regex.Replace(p, @"\s+", " ").Trim())
                .Where(p => p.Length > 0)
                .ToList();

            // Lecture 1
            if (parts.Length > 0)
                data.BibleReading1 = SafeReading(parts[0]);

            // Chants : toute partie qui contient un numéro de chant.
            // Le nombre de parties varie selon les jours, on ne fige donc
            // aucun index : Song1 = 1re chanson trouvée, Song2 = la dernière.
            var songs = new List<Song>();
            for (var i = 1; i < parts.Length; i++)
            {
                var song = SafeSong(parts[i]);
                if (song is not null) songs.Add(song);
            }
            if (songs.Count > 0)
            {
                data.Song1 = songs[0];
                if (songs.Count > 1) data.Song2 = songs[^1];
            }
        }

        // =========================
        // TEXTE BIBLIQUE (div.soratra-masina)
        // =========================
        var bibleBlock = content.QuerySelector("div.soratra-masina");
        if (bibleBlock is not null)
        {
            var h5 = bibleBlock.QuerySelector("h5");
            if (h5 is not null) data.VerseOfDay = SafeReading(Text(h5));

            // On garde le HTML biblique, comme le mobile.
            data.BibleText = bibleBlock.InnerHtml;

            // Texte lisible du passage (utilisé par la page Mofonaina).
            data.ReadingParagraphs = bibleBlock.QuerySelectorAll("p")
                .Select(p => Text(p))
                .Where(t => t.Length > 0)
                .ToList();
            if (data.ReadingParagraphs.Count == 0)
            {
                var plain = Text(bibleBlock);
                if (plain.Length > 0) data.ReadingParagraphs.Add(plain);
            }
        }

        // =========================
        // RÉFLEXION + QUESTION (div.mb-3)
        // =========================
        var reflectionBlock = content.QuerySelector("div.mb-3");
        if (reflectionBlock is not null)
        {
            var sections = new List<ReflectionSection>();
            ReflectionSection? currentSection = null;
            string? mainTitle = null;
            string? author = null;

            foreach (var el in reflectionBlock.Children)
            {
                var text = Text(el);
                if (text.Length == 0) continue;

                // Auteur
                if (text.Contains("Foibe Sampana Sekoly Alahady", StringComparison.Ordinal))
                {
                    author = text;
                    continue;
                }

                var hasStrong = el.QuerySelector("strong") is not null;

                // Titre principal = premier bloc en gras
                if (hasStrong && mainTitle is null)
                {
                    mainTitle = text;
                    continue;
                }

                // Chaque bloc en gras suivant ouvre une section
                if (hasStrong)
                {
                    currentSection = new ReflectionSection { Title = text };
                    sections.Add(currentSection);
                    continue;
                }

                // Paragraphes (l'intro avant la 1re section a sa propre section)
                if (currentSection is null)
                {
                    currentSection = new ReflectionSection();
                    sections.Add(currentSection);
                }
                currentSection.Paragraphs.Add(text);
            }

            // Le h2 de l'article reste le vrai titre. Le premier bloc en gras
            // ne sert que de repli quand la page n'a pas de h2 lisible.
            if (string.IsNullOrWhiteSpace(data.Title)) data.Title = mainTitle;
            data.Sections = sections;
            data.Author = author;
        }

        return data;
    }

    // =========================
    // SAFE PARSERS
    // =========================

    private static BibleRefParser.ParsedRef? SafeReading(string? text)
    {
        try
        {
            if (text is null) return null;
            text = text.Trim();

            // Espaces insécables ignorées par les regex
            text = text.Replace('\u00a0', ' ');

            // "Sal. 108. 1. 4" (chapitre. verset début. verset fin)
            // → "Sal. 108:1-4". Testé AVANT la règle deux nombres.
            text = Regex.Replace(text, @"(\d+)\s*\.\s*(\d+)\s*\.\s*(\d+)", "$1:$2-$3");

            // "Sal 66.1-7" → "Sal 66:1-7" ; "Sal 66.1" → "Sal 66:1"
            text = Regex.Replace(text, @"(\d+)\s*\.\s*(\d+)", "$1:$2");

            text = text.Replace(',', ':');

            return BibleRefParser.Parse(text);
        }
        catch
        {
            return null;
        }
    }

    private static Song? SafeSong(string? text)
    {
        try
        {
            if (text is null) return null;
            return ParseSong(text.Trim());
        }
        catch
        {
            return null;
        }
    }

    // =========================
    // SONGPARSER (portage)
    // =========================

    private static readonly Regex NumberPattern = new(@"(\d+)", RegexOptions.Compiled);

    // Sokajy reconnus : "FFPM 790", "FF 3", "Hira 12", "Antema 5"…
    // \b : "ffpm" n'est jamais mangé par "ff".
    private static readonly Regex CategoryPattern = new(
        @"\b(ffpm|ff|antema|tsanta|safif)\b", RegexOptions.Compiled);

    private static Song ParseSong(string text)
    {
        var lowered = text.Trim().ToLowerInvariant();
        var category = DetectCategory(lowered);

        var match = NumberPattern.Match(lowered);
        if (!match.Success)
            throw new ArgumentException("No song number found in: " + text);

        var number = int.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture);
        return new Song
        {
            Id = $"{category}_{number}",
            Number = number,
            Category = category,
            Title = ""
        };
    }

    private static string DetectCategory(string lowered)
    {
        // "Hira..." : ancienne écriture du site = FFPM
        if (lowered.StartsWith("hira", StringComparison.Ordinal)) return "ffpm";
        var m = CategoryPattern.Match(lowered);
        return m.Success ? m.Groups[1].Value : "ff";
    }

    // =========================
    // TEXTE
    // =========================

    /// <summary>Équivalent de jsoup Element.text() : espaces normalisés.</summary>
    private static string Text(IElement element) =>
        Regex.Replace(element.TextContent, @"\s+", " ").Trim();
}
