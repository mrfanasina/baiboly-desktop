using System.Text;
using BaibolyDesktop.Data;
using BaibolyDesktop.Models;

namespace BaibolyDesktop.Services;

/// <summary>
/// Construit la liste des diapositives projetées (et exportées en PowerPoint)
/// à partir d'un passage biblique, d'un hira, d'un fanekena ou d'un programme
/// de culte (Fandaharana / Litorjia). C'est ici que « mode culte » et
/// « mode lecture » trouvent leur contenu, l'affichage restant identique.
/// </summary>
public static class ProjectionDeckBuilder
{
    private const int MaxTextChars = 420;

    // =====================================================
    // LECTURE : un verset ou un hira seulement
    // =====================================================

    public static List<ProjectionSlide> FromVerses(IEnumerable<Verse> verses, string reference)
    {
        var slides = new List<ProjectionSlide>();
        foreach (var verse in verses)
        {
            var text = Clean(verse.Text);
            if (text.Length == 0) continue;

            slides.Add(new ProjectionSlide
            {
                Kind = ProjectionSlide.KindVerse,
                Reference = VerseReference(reference, verse.Number),
                Title = verse.Title ?? "",
                Text = text
            });
        }
        return slides;
    }

    public static List<ProjectionSlide> FromSong(
        Song song,
        IEnumerable<SongVerse> verses,
        IReadOnlyCollection<int>? stanzas = null)
    {
        var label = $"{song.Category.ToUpperInvariant()} {song.Number}".Trim();
        var all = verses.ToList();
        var chosen = stanzas is { Count: > 0 }
            ? all.Where(v => v.IsRefrain || stanzas.Contains(v.Number)).ToList()
            : all;
        if (chosen.Count == 0) chosen = all;

        var slides = new List<ProjectionSlide>();
        foreach (var verse in chosen)
        {
            var text = Clean(verse.Text);
            if (text.Length == 0) continue;

            slides.Add(new ProjectionSlide
            {
                Kind = ProjectionSlide.KindSong,
                Reference = label,
                Title = verse.IsRefrain
                    ? "Fiverenany"
                    : verse.Number > 0 ? $"Andininy {verse.Number}" : "",
                Text = text
            });
        }

        if (slides.Count == 0)
        {
            var title = song.DisplayTitle;
            if (title.Length > 0) slides.Add(TextSlide(label, "", title));
        }
        return slides;
    }

    public static List<ProjectionSlide> FromCreed(Creed creed)
    {
        var slides = new List<ProjectionSlide>();
        foreach (var block in SplitForSlides(creed.Text, MaxTextChars))
        {
            slides.Add(new ProjectionSlide
            {
                Kind = ProjectionSlide.KindCreed,
                Reference = creed.DisplayName,
                Text = block
            });
        }
        return slides;
    }

    // =====================================================
    // MODE CULTE : programme Fandaharana / Litorjia
    // =====================================================

    public static List<ProjectionSlide> FromWorshipProgram(
        WorshipProgram program,
        IEnumerable<ProgramItem> items,
        BibleDatabase bible,
        WorshipDatabase worship,
        bool separators = false)
    {
        var slides = new List<ProjectionSlide>();
        var songsByCategory = new Dictionary<string, List<Song>>(StringComparer.OrdinalIgnoreCase);

        foreach (var item in items)
        {
            // Séparateur : une diapositive de section avant chaque étape.
            if (separators)
            {
                var label = string.IsNullOrWhiteSpace(item.DisplayTitle)
                    ? item.TypeLabel
                    : item.DisplayTitle;
                if (!string.IsNullOrWhiteSpace(label))
                    slides.Add(TitleSlide(item.TypeLabel, label));
            }

            switch (item.Type)
            {
                case "song":
                    AddSong(slides, item.Reference, null, worship, songsByCategory);
                    break;

                case "fanekena":
                    AddCreed(slides, item.Reference, worship);
                    break;

                default:
                    // Vakiteny : une vraie référence biblique est résolue ;
                    // les autres types restent un simple texte de programme.
                    if (!AddBible(slides, item.Reference, bible) &&
                        !string.IsNullOrWhiteSpace(item.Title))
                    {
                        slides.Add(TextSlide(item.TypeLabel, item.DisplayTitle,
                            item.Description ?? ""));
                    }
                    break;
            }
        }

        if (slides.Count == 0)
            slides.Add(TextSlide(program.Name, "", program.Name));
        return slides;
    }

    public static List<ProjectionSlide> FromLitProgram(
        LitProgram program,
        BibleDatabase bible,
        WorshipDatabase worship)
    {
        var slides = new List<ProjectionSlide>();
        if (program.Root is null) return slides;

        var songsByCategory = new Dictionary<string, List<Song>>(StringComparer.OrdinalIgnoreCase);

        foreach (var node in program.Flatten())
        {
            switch (node.Type)
            {
                case LitNode.TypeSection:
                case LitNode.TypeTitle:
                    slides.Add(new ProjectionSlide
                    {
                        Kind = ProjectionSlide.KindTitle,
                        Reference = program.Title,
                        Text = node.DisplayTitle
                    });
                    break;

                case LitNode.TypeHymn:
                    if (node.HymnNumber is null)
                    {
                        slides.Add(TextSlide(node.TypeLabel, node.DisplayTitle, node.Summary));
                        break;
                    }
                    AddSong(slides, $"{node.HymnBook} {node.HymnNumber}",
                        node.HymnStanzas, worship, songsByCategory);
                    break;

                case LitNode.TypeBible:
                {
                    var added = false;
                    foreach (var reference in node.BibleRefs)
                        added |= AddBible(slides, reference.Reading, bible);
                    if (!added) slides.Add(TextSlide(node.DisplayTitle, "",
                        string.Join(" · ", node.BibleRefs.Select(r => r.Display))));
                    break;
                }

                case LitNode.TypeCreed:
                    AddCreed(slides, "v" + (node.CreedVersion ?? 1), worship);
                    break;

                case LitNode.TypePrayer:
                    slides.Add(TextSlide(node.DisplayTitle,
                        LitNode.PrayerKindLabel(node.PrayerKind),
                        string.IsNullOrWhiteSpace(node.Note) ? node.DisplayTitle : node.Note));
                    break;

                default:
                    if (!string.IsNullOrWhiteSpace(node.Body))
                        slides.Add(TextSlide(node.DisplayTitle, "", node.Body));
                    else if (!string.IsNullOrWhiteSpace(node.Note))
                        slides.Add(TextSlide(node.DisplayTitle, "", node.Note));
                    break;
            }
        }

        if (slides.Count == 0)
            slides.Add(TextSlide(program.Title, "", program.Title));
        return slides;
    }

    // =====================================================
    // OUTILS
    // =====================================================

    /// <summary>Diapositive séparateur : un grand titre seul.</summary>
    public static ProjectionSlide TitleSlide(string reference, string title) =>
        new()
        {
            Kind = ProjectionSlide.KindTitle,
            Reference = reference ?? "",
            Text = Clean(title)
        };

    public static ProjectionSlide TextSlide(string reference, string title, string text) =>
        new()
        {
            Kind = ProjectionSlide.KindText,
            Reference = reference ?? "",
            Title = title ?? "",
            Text = Clean(text)
        };

    /// <summary>« Gen 1 » + 16 → « Gen 1:16 » ; une plage garde sa référence.</summary>
    public static string VerseReference(string reference, int number)
    {
        if (string.IsNullOrWhiteSpace(reference)) return number.ToString();
        return reference.Contains(':') ? reference : $"{reference}:{number}";
    }

    private static bool AddBible(List<ProjectionSlide> slides, string reference, BibleDatabase bible)
    {
        if (string.IsNullOrWhiteSpace(reference)) return false;

        var parsed = BibleRefParser.Parse(reference);
        if (parsed is null) return false;

        var resolved = bible.ResolveParsedReference(parsed);
        if (resolved.Verses.Count == 0) return false;

        slides.AddRange(FromVerses(resolved.Verses, resolved.Reference));
        return true;
    }

    private static void AddSong(
        List<ProjectionSlide> slides,
        string reference,
        IReadOnlyCollection<int>? stanzas,
        WorshipDatabase worship,
        Dictionary<string, List<Song>> cache)
    {
        var parts = (reference ?? "").Trim().Split(
            new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length < 2 || !int.TryParse(parts[^1], out var number))
        {
            slides.Add(TextSlide(reference ?? "", "", reference ?? ""));
            return;
        }

        var category = string.Join(" ", parts[..^1]).ToUpperInvariant();
        if (!cache.TryGetValue(category, out var songs))
        {
            songs = worship.GetSongs(category);
            cache[category] = songs;
        }

        var song = songs.FirstOrDefault(s => s.Number == number);
        if (song is null)
        {
            slides.Add(TextSlide($"{category} {number}", "", $"{category} {number}"));
            return;
        }

        var verses = worship.GetSongVerses(song.Id);
        if (verses.Count == 0)
        {
            slides.Add(TextSlide($"{category} {number}", song.DisplayTitle, song.FirstVerse));
            return;
        }
        slides.AddRange(FromSong(song, verses, stanzas));
    }

    private static void AddCreed(List<ProjectionSlide> slides, string? code, WorshipDatabase worship)
    {
        var target = (code ?? "").Trim();
        var creed = worship.GetCreeds().FirstOrDefault(c =>
            string.Equals(c.Code, target, StringComparison.OrdinalIgnoreCase));

        if (creed is null)
        {
            if (target.Length > 0) slides.Add(TextSlide(target, "", target));
            return;
        }
        slides.AddRange(FromCreed(creed));
    }

    /// <summary>
    /// Découpe un long texte (fanekena, prière, commentaire) en blocs
    /// raisonnables : d'abord les paragraphes/phrases, puis les mots.
    /// </summary>
    public static IEnumerable<string> SplitForSlides(string? text, int maxChars = MaxTextChars)
    {
        var clean = Clean(text ?? "");
        if (clean.Length == 0) yield break;
        if (clean.Length <= maxChars)
        {
            yield return clean;
            yield break;
        }

        var block = new StringBuilder();
        foreach (var sentence in clean.Split(new[] { '\n' }, StringSplitOptions.RemoveEmptyEntries))
        {
            foreach (var word in sentence.Split(' ', StringSplitOptions.RemoveEmptyEntries))
            {
                if (block.Length > 0 && block.Length + word.Length + 1 > maxChars)
                {
                    yield return block.ToString();
                    block.Clear();
                }
                if (block.Length > 0) block.Append(' ');
                block.Append(word);
            }
            if (block.Length > 0 && block.Length >= maxChars / 2)
            {
                yield return block.ToString();
                block.Clear();
            }
        }
        if (block.Length > 0) yield return block.ToString();
    }

    private static string Clean(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return "";
        var lines = text.Replace("\r\n", "\n").Replace('\r', '\n')
            .Split('\n')
            .Select(line => string.Join(" ", line.Split(
                new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries)))
            .Where(line => line.Length > 0);
        return string.Join("\n", lines).Trim();
    }
}
