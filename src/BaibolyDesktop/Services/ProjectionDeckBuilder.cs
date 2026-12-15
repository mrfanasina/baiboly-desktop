using System.Text;
using System.Text.RegularExpressions;
using BaibolyDesktop.Data;
using BaibolyDesktop.Models;

namespace BaibolyDesktop.Services;

/// <summary>
/// Construit la liste des diapositives projetées (et exportées en PowerPoint)
/// à partir d'un passage biblique, d'un hira, d'un fanekena ou d'un programme
/// de culte (Fandaharana / Litorjia).
///
/// Mise en page calquée sur le PowerPoint de référence :
///   - une diapositive de titre avant chaque lecture (« SALAMO » + « 8:1-2 »)
///     et avant chaque chant (« HIRA » + « FFPM 790:1-3 ») ;
///   - 4 lignes maximum par diapositive, en très grand corps (96 à 115 pt) ;
///   - aucun bandeau de référence sur les diapositives de texte ;
///   - les fonds du modèle (parchemin, partition, bible et lys, bible et fleurs).
/// </summary>
public static class ProjectionDeckBuilder
{
    private const int MaxTextChars = 420;

    // Fonds du PowerPoint de référence (dossier images/).
    public const string BackgroundContent = "5191943ef58077b89d092c8b024cb904.jpg";
    public const string BackgroundSongTitle = "6fb0d73cf23243aef30018ee562f7535.jpg";
    public const string BackgroundReadingTitle = "4baaff0bed14da6f5a13445814d82e4f.jpg";
    public const string BackgroundTitle = "959f50a7dda6caa020932a8ed1bc8c8a.jpg";

    // Mise en page : largeur utile d'une diapositive 16:9 et corps énormes.
    public const double BoxWidthIn = 13.03;
    public const double SafeIn = 0.10;
    public const double UsableWidthPt = (BoxWidthIn - SafeIn) * 72.0; // ≈ 931 pt
    public const double MinBodySize = 96;
    public const double MaxBodySize = 115;
    public const double MaxTitleSize = 166;
    public const double TitleBoxHeightPt = 6.2 * 72.0;

    private static readonly HashSet<string> NoEnd = new(StringComparer.OrdinalIgnoreCase)
    {
        "ny", "sy", "no", "ka", "ary", "dia", "na", "ho", "ry", "mba", "tsy",
        "izay", "hoe", "an", "amin", "tamin", "amin'ny", "tamin'ny", "ao",
        "an'ny", "fa", "sa", "nefa", "kanefa"
    };

    private static readonly HashSet<string> NoStart = new(StringComparer.OrdinalIgnoreCase)
    {
        "kosa", "koa", "ihany", "aza", "va", "ve", "anie", "tokoa", "o", "ô", "re", "e"
    };

    // =====================================================
    // LECTURE : un verset ou un hira seulement
    // =====================================================

    public static List<ProjectionSlide> FromVerses(IEnumerable<Verse> verses, string reference)
    {
        var slides = new List<ProjectionSlide>();
        var list = verses.Where(v => !string.IsNullOrWhiteSpace(v.Text)).ToList();
        if (list.Count == 0) return slides;

        // Le titre du passage d'abord (« SALAMO » / « 8:1-2 »).
        AddReadingTitle(slides, reference);

        var tokens = new List<string>();
        foreach (var verse in list)
        {
            if (verse.Number > 0) tokens.Add($"{verse.Number}.");
            tokens.AddRange(TokensOf(verse.Text));
        }
        AddTextFlow(slides, tokens, ProjectionSlide.KindVerse, reference);
        return slides;
    }

    public static List<ProjectionSlide> FromSong(
        Song song,
        IEnumerable<SongVerse> verses,
        IReadOnlyCollection<int>? stanzas = null)
    {
        var category = (song.Category ?? "").ToUpperInvariant();
        var label = $"{category} {song.Number}".Trim();
        var all = verses.Where(v => !string.IsNullOrWhiteSpace(v.Text)).ToList();
        var chosen = stanzas is { Count: > 0 }
            ? all.Where(v => v.IsRefrain || stanzas.Contains(v.Number)).ToList()
            : all;
        if (chosen.Count == 0) chosen = all;

        var slides = new List<ProjectionSlide>();
        var stanzaNumbers = chosen
            .Where(v => !v.IsRefrain && v.Number > 0)
            .Select(v => v.Number)
            .Distinct()
            .ToList();
        slides.Add(SongTitleSlide(category, song.Number, stanzaNumbers, label));

        if (chosen.Count == 0)
        {
            var title = song.DisplayTitle;
            if (title.Length > 0)
                AddTextFlow(slides, TokensOf(title), ProjectionSlide.KindSong, label);
            return slides;
        }

        // Un seul flux de lignes : les couplets et le refrain sont numérotés
        // (1., 2., ...) puis découpés en diapositives de 4 lignes maximum.
        var tokens = new List<string>();
        var counter = 0;
        foreach (var verse in chosen)
        {
            var words = TokensOf(verse.Text);
            if (words.Count == 0) continue;
            if (verse.IsRefrain)
            {
                tokens.AddRange(words);
            }
            else
            {
                counter++;
                tokens.Add($"{counter}.");
                tokens.AddRange(words);
            }
        }
        AddTextFlow(slides, tokens, ProjectionSlide.KindSong, label);
        return slides;
    }

    public static List<ProjectionSlide> FromCreed(Creed creed)
    {
        var slides = new List<ProjectionSlide>
        {
            MakeTitleSlide("FANEKEM-PINOANA", creed.DisplayName)
        };
        AddTextFlow(slides, TokensOf(creed.Text), ProjectionSlide.KindCreed, creed.DisplayName);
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
                        slides.Add(TitleSlide(item.TypeLabel, item.DisplayTitle));
                        if (!string.IsNullOrWhiteSpace(item.Description))
                            AddTextFlow(slides, TokensOf(item.Description),
                                ProjectionSlide.KindText, item.DisplayTitle);
                    }
                    break;
            }
        }

        if (slides.Count == 0)
            slides.Add(MakeTitleSlide(program.Name, program.Name));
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
                    if (!string.IsNullOrWhiteSpace(node.DisplayTitle))
                        slides.Add(MakeTitleSlide(node.DisplayTitle, node.TypeLabel));
                    break;

                case LitNode.TypeHymn:
                    if (node.HymnNumber is null)
                    {
                        slides.Add(MakeTitleSlide(node.DisplayTitle, "Hira"));
                        if (!string.IsNullOrWhiteSpace(node.Summary) &&
                            !string.Equals(node.Summary, "hamenoana", StringComparison.OrdinalIgnoreCase))
                            AddTextFlow(slides, TokensOf(node.Summary),
                                ProjectionSlide.KindText, node.DisplayTitle);
                        break;
                    }
                    AddSong(slides, $"{node.HymnBook} {node.HymnNumber}".Trim(),
                        node.HymnStanzas, worship, songsByCategory);
                    break;

                case LitNode.TypeBible:
                    AddBibleNode(slides, node, bible);
                    break;

                case LitNode.TypeCreed:
                    AddCreed(slides, "v" + (node.CreedVersion ?? 1), worship);
                    break;

                case LitNode.TypePrayer:
                    slides.Add(MakeTitleSlide(node.DisplayTitle,
                        LitNode.PrayerKindLabel(node.PrayerKind)));
                    if (!string.IsNullOrWhiteSpace(node.Note) &&
                        !string.Equals(node.Note.Trim(), node.DisplayTitle.Trim(),
                            StringComparison.OrdinalIgnoreCase))
                        AddTextFlow(slides, TokensOf(node.Note),
                            ProjectionSlide.KindText, node.DisplayTitle);
                    break;

                default:
                    slides.Add(MakeTitleSlide(node.DisplayTitle, node.TypeLabel));
                    if (!string.IsNullOrWhiteSpace(node.Body))
                        AddTextFlow(slides, TokensOf(node.Body),
                            ProjectionSlide.KindText, node.DisplayTitle);
                    else if (!string.IsNullOrWhiteSpace(node.Note) &&
                             !string.Equals(node.Note.Trim(), node.DisplayTitle.Trim(),
                                 StringComparison.OrdinalIgnoreCase))
                        AddTextFlow(slides, TokensOf(node.Note),
                            ProjectionSlide.KindText, node.DisplayTitle);
                    break;
            }
        }

        if (slides.Count == 0)
            slides.Add(MakeTitleSlide(program.Title, program.Title));
        return slides;
    }

    // =====================================================
    // OUTILS
    // =====================================================

    /// <summary>Diapositive séparateur : un grand titre seul.</summary>
    public static ProjectionSlide TitleSlide(string reference, string title) =>
        MakeTitleSlide(title, reference ?? "");

    public static ProjectionSlide TextSlide(string reference, string title, string text) =>
        new()
        {
            Kind = ProjectionSlide.KindText,
            Reference = reference ?? "",
            Title = title ?? "",
            Text = Clean(text),
            BackgroundImage = BackgroundContent
        };

    /// <summary>« Gen 1 » + 16 → « Gen 1:16 » ; une plage garde sa référence.</summary>
    public static string VerseReference(string reference, int number)
    {
        if (string.IsNullOrWhiteSpace(reference)) return number.ToString();
        return reference.Contains(':') ? reference : $"{reference}:{number}";
    }

    // =====================================================
    // MESURE ET DÉCOUPAGE DES LIGNES (comme le modèle)
    // =====================================================

    /// <summary>Largeur estimée d'un texte, en cadratins (em).</summary>
    public static double TextWidthEm(string? text)
    {
        if (string.IsNullOrEmpty(text)) return 0;
        var em = 0.0;
        foreach (var ch in text)
        {
            em += ch switch
            {
                ' ' => 0.29,
                'i' or 'l' or 'I' or '.' or ',' or ';' or ':' or '\'' or '’' or '!' or '|' => 0.29,
                'j' or 'r' or 't' or 'f' or '(' or ')' or '[' or ']' or '-' or '/' => 0.38,
                'm' or 'w' => 0.85,
                'M' or 'W' => 0.95,
                _ when char.IsUpper(ch) => 0.70,
                _ when char.IsDigit(ch) => 0.59,
                _ => 0.56
            };
        }
        return em;
    }

    public static double TextWidthPt(string text, double size, bool bold = false) =>
        TextWidthEm(text) * size * (bold ? 1.06 : 1.0);

    public static bool FitsWidth(string text, double size, bool bold = false, double? widthPt = null) =>
        TextWidthPt(text, size, bold) <= (widthPt ?? UsableWidthPt) * 0.99;

    /// <summary>Réduit le corps jusqu'à ce que la ligne tienne dans la largeur.</summary>
    public static double FitSizeToWidth(
        string text, double size, bool bold = false, double? widthPt = null)
    {
        var em = TextWidthEm(text) * (bold ? 1.06 : 1.0);
        if (em <= 0) return size;
        var max = Math.Floor((widthPt ?? UsableWidthPt) * 0.99 / em);
        return Math.Max(10, Math.Min(size, max));
    }

    private static List<string> TokensOf(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return new List<string>();
        var collapsed = Regex.Replace(
            text.Replace("\r", " ").Replace("\n", " ").Replace('\u00a0', ' '),
            @"\s+", " ").Trim();
        if (collapsed.Length == 0) return new List<string>();
        return collapsed.Split(' ', StringSplitOptions.RemoveEmptyEntries).ToList();
    }

    private static List<string> SplitLongTokens(IEnumerable<string> tokens)
    {
        var list = new List<string>();
        foreach (var token in tokens)
        {
            if (FitsWidth(token, MinBodySize) || token.Length < 6)
            {
                list.Add(token);
                continue;
            }
            // Coupe à l'apostrophe la plus proche du milieu (fiadanan’ | Andriamanitra).
            var cut = -1;
            var best = int.MaxValue;
            for (var i = 0; i < token.Length - 1; i++)
            {
                if (token[i] is not ('\'' or '’')) continue;
                var distance = Math.Abs(i + 1 - token.Length / 2);
                if (distance >= best) continue;
                best = distance;
                cut = i;
            }
            if (cut < 0)
            {
                list.Add(token);
                continue;
            }
            list.Add(token[..(cut + 1)]);
            var rest = token[(cut + 1)..].Trim();
            if (rest.Length > 0) list.Add(rest);
        }
        return list;
    }

    private static string WordKey(string word) =>
        word.Trim(' ', '.', ',', ';', ':', '!', '?', '«', '»', '(', ')')
            .ToLowerInvariant().Replace('’', '\'');

    private static List<List<string>> WrapTokens(
        IReadOnlyList<string> tokens, double size, double fill = 1.0)
    {
        var limit = UsableWidthPt * fill;
        var lines = new List<List<string>>();
        var current = new List<string>();
        foreach (var token in tokens)
        {
            var candidate = current.Count == 0 ? token : string.Join(" ", current) + " " + token;
            if (current.Count == 0 || TextWidthPt(candidate, size) <= limit)
            {
                current.Add(token);
            }
            else
            {
                lines.Add(current);
                current = new List<string> { token };
            }
        }
        if (current.Count > 0) lines.Add(current);
        RepairLines(lines, size, fill);
        return lines;
    }

    private static void RepairLines(List<List<string>> lines, double size, double fill)
    {
        var limit = UsableWidthPt * fill;
        bool Fits(List<string> line) => TextWidthPt(string.Join(" ", line), size) <= limit;
        if (lines.Count == 0) return;

        for (var pass = 0; pass < 4; pass++)
        {
            var changed = false;

            // Un mot court ne reste pas seul sur sa ligne.
            for (var i = 0; i < lines.Count && lines.Count > 1; i++)
            {
                if (lines[i].Count != 1 || lines[i][0].Length > 3) continue;
                if (i > 0)
                {
                    var merged = lines[i - 1].Concat(lines[i]).ToList();
                    if (Fits(merged))
                    {
                        lines[i - 1] = merged;
                        lines.RemoveAt(i);
                        i--;
                        changed = true;
                        continue;
                    }
                }
                if (i + 1 < lines.Count)
                {
                    var merged = lines[i].Concat(lines[i + 1]).ToList();
                    if (Fits(merged))
                    {
                        lines[i] = merged;
                        lines.RemoveAt(i + 1);
                        changed = true;
                    }
                }
            }

            // Un mot d'appui (ny, sy, ...) ne finit pas une ligne ; un numéro
            // de verset reste collé au premier mot de son verset.
            for (var i = 0; i < lines.Count - 1; i++)
            {
                var guard = 0;
                while (guard++ < 3 && lines[i].Count > 1 &&
                       NoEnd.Contains(WordKey(lines[i][^1])))
                {
                    var moved = new List<string> { lines[i][^1] };
                    moved.AddRange(lines[i + 1]);
                    if (!Fits(moved)) break;
                    lines[i].RemoveAt(lines[i].Count - 1);
                    lines[i + 1] = moved;
                    changed = true;
                }

                var last = lines[i][^1];
                if (lines[i].Count > 1 && Regex.IsMatch(last, @"^\d+\.$"))
                {
                    var moved = new List<string> { last };
                    moved.AddRange(lines[i + 1]);
                    if (Fits(moved))
                    {
                        lines[i].RemoveAt(lines[i].Count - 1);
                        lines[i + 1] = moved;
                        changed = true;
                    }
                }
            }

            // Une particule d'appui (kosa, koa, ...) n'ouvre pas une ligne.
            for (var i = 1; i < lines.Count; i++)
            {
                var guard = 0;
                while (guard++ < 3 && lines[i].Count > 1 &&
                       NoStart.Contains(WordKey(lines[i][0])))
                {
                    var candidate = lines[i - 1].Concat(new[] { lines[i][0] }).ToList();
                    if (!Fits(candidate)) break;
                    lines[i - 1] = candidate;
                    lines[i].RemoveAt(0);
                    changed = true;
                }
            }

            if (!changed) break;
        }

        // La dernière ligne ne porte pas un ou deux petits mots tout seuls.
        if (lines.Count > 1)
        {
            var last = lines[^1];
            var prev = lines[^2];
            if (last.Count <= 2 && prev.Count > 1)
            {
                var candidate = new List<string> { prev[^1] };
                candidate.AddRange(last);
                if (Fits(candidate))
                {
                    last.Insert(0, prev[^1]);
                    prev.RemoveAt(prev.Count - 1);
                }
            }
        }
    }

    /// <summary>Découpe une suite de lignes en diapositives de 4 lignes maximum.\n    /// Un numéro de verset ouvre une diapositive dès que la page en cours\n    /// compte déjà 3 lignes.</summary>
    private static List<List<string>> PaginateLines(IReadOnlyList<string> lines)
    {
        var chunks = new List<List<string>>();
        var current = new List<string>();
        foreach (var line in lines)
        {
            if (Regex.IsMatch(line, @"^\d+\.") && current.Count >= 3)
            {
                chunks.Add(current);
                current = new List<string> { line };
                continue;
            }
            current.Add(line);
            if (current.Count == 4)
            {
                chunks.Add(current);
                current = new List<string>();
            }
        }
        if (current.Count > 0) chunks.Add(current);

        while (chunks.Count > 1 && chunks[^1].Count < 3 &&
               chunks[^2].Count + chunks[^1].Count <= 4)
        {
            chunks[^2].AddRange(chunks[^1]);
            chunks.RemoveAt(chunks.Count - 1);
        }
        return chunks;
    }

    private static double FitBlockSize(IReadOnlyList<string> lines)
    {
        if (lines.Count == 0) return MaxBodySize;
        var maxEm = lines.Max(TextWidthEm);
        if (maxEm <= 0) return MaxBodySize;
        var size = Math.Floor(UsableWidthPt * 0.99 / maxEm);
        return Math.Clamp(size, MinBodySize, MaxBodySize);
    }

    private static double FitTitleBlockSize(
        IReadOnlyList<string> lines, double maxSize, double minSize)
    {
        if (lines.Count == 0) return maxSize;
        var maxEm = lines.Max(TextWidthEm) * 1.06; // gras
        if (maxEm <= 0) return maxSize;
        var byWidth = Math.Floor(UsableWidthPt * 0.99 / maxEm);
        var byHeight = lines.Count > 0
            ? TitleBoxHeightPt / (lines.Count * 1.25)
            : maxSize;
        var size = Math.Min(maxSize, Math.Min(byWidth, byHeight));
        return Math.Max(minSize, size);
    }

    // =====================================================
    // CONSTRUCTION DES DIAPOSITIVES
    // =====================================================

    /// <summary>Flux de texte : lignes pleines, 4 par diapositive, corps 96–115 pt.</summary>
    private static void AddTextFlow(
        List<ProjectionSlide> slides, IEnumerable<string> tokens,
        string kind, string reference)
    {
        var expanded = SplitLongTokens(tokens);
        if (expanded.Count == 0) return;

        var lines = WrapTokens(expanded, MinBodySize)
            .Select(line => string.Join(" ", line))
            .Where(line => line.Length > 0)
            .ToList();
        if (lines.Count == 0) return;

        foreach (var chunk in PaginateLines(lines))
        {
            var size = FitBlockSize(chunk);
            slides.Add(new ProjectionSlide
            {
                Kind = kind,
                Reference = reference ?? "",
                Text = string.Join("\n", chunk),
                FontSize = size,
                BackgroundImage = BackgroundContent,
                Paginated = true
            });
        }
    }

    private static string StanzaSpec(IEnumerable<int> numbers)
    {
        var list = numbers.Distinct().OrderBy(n => n).ToList();
        if (list.Count == 0) return "";
        if (list.Count == 1) return list[0].ToString();
        var contiguous = true;
        for (var i = 1; i < list.Count; i++)
        {
            if (list[i] != list[i - 1] + 1)
            {
                contiguous = false;
                break;
            }
        }
        return contiguous ? $"{list[0]}-{list[^1]}" : string.Join(",", list);
    }

    /// <summary>Titre de passage : le livre sur la première ligne, la référence\n    /// (« 8:1-2 ») sur la suivante.</summary>
    private static void AddReadingTitle(List<ProjectionSlide> slides, string reference)
    {
        var full = (reference ?? "").Trim();
        if (full.Length == 0) return;

        var match = Regex.Match(full, @"^(.*?)\s+(\d.*)$");
        var book = match.Success ? match.Groups[1].Value.Trim() : full;
        var spec = match.Success ? match.Groups[2].Value.Trim() : "";

        var bookLines = WrapTokens(TokensOf(book.ToUpperInvariant()), MaxBodySize)
            .Select(line => string.Join(" ", line))
            .ToList();
        if (bookLines.Count == 0) bookLines.Add(book.ToUpperInvariant());
        if (spec.Length > 0) bookLines.Add(spec);

        if (bookLines.Count > 3)
        {
            bookLines = WrapTokens(TokensOf($"{book} {spec}".ToUpperInvariant()), MinBodySize)
                .Select(line => string.Join(" ", line))
                .ToList();
        }
        if (bookLines.Count > 3) bookLines = bookLines.Take(3).ToList();

        slides.Add(new ProjectionSlide
        {
            Kind = ProjectionSlide.KindReadingTitle,
            Reference = full,
            Text = string.Join("\n", bookLines),
            FontSize = FitTitleBlockSize(bookLines, MaxBodySize, 85),
            BackgroundImage = BackgroundReadingTitle,
            Paginated = true
        });
    }

    private static ProjectionSlide SongTitleSlide(
        string category, int number, IReadOnlyCollection<int> stanzas, string reference)
    {
        var label = $"{category} {number}".Trim();
        if (stanzas is { Count: > 0 })
            label += ":" + StanzaSpec(stanzas);
        var refLines = WrapTokens(TokensOf(label.ToUpperInvariant()), MaxBodySize)
            .Select(line => string.Join(" ", line))
            .ToList();
        if (refLines.Count == 0) refLines.Add(label);

        var lines = new List<string> { "HIRA" };
        lines.AddRange(refLines);
        return new ProjectionSlide
        {
            Kind = ProjectionSlide.KindSongTitle,
            Reference = reference ?? label,
            Text = string.Join("\n", lines),
            FontSize = 138,
            BackgroundImage = BackgroundSongTitle,
            Paginated = true
        };
    }

    private static ProjectionSlide MakeTitleSlide(
        string? title, string reference = "", bool uppercase = true)
    {
        var display = uppercase ? (title ?? "").ToUpperInvariant() : (title ?? "");
        var tokens = TokensOf(display);
        var lines = tokens.Count == 0
            ? new List<string>()
            : WrapTokens(tokens, MaxBodySize).Select(line => string.Join(" ", line)).ToList();
        if (lines.Count > 3)
            lines = WrapTokens(TokensOf(display), MinBodySize)
                .Select(line => string.Join(" ", line)).ToList();
        if (lines.Count > 4) lines = lines.Take(4).ToList();

        return new ProjectionSlide
        {
            Kind = ProjectionSlide.KindTitle,
            Reference = reference ?? "",
            Text = string.Join("\n", lines),
            FontSize = FitTitleBlockSize(lines, MaxTitleSize, 60),
            BackgroundImage = BackgroundTitle,
            Paginated = true
        };
    }

    private static ProjectionSlide MakeRecapSlide(IReadOnlyList<string> lines)
    {
        var output = new List<string> { "VAKITENY" };
        foreach (var line in lines.Skip(1))
        {
            var wrapped = WrapTokens(TokensOf(line), MinBodySize)
                .Select(part => string.Join(" ", part));
            output.AddRange(wrapped);
        }
        if (output.Count > 4) output = output.Take(4).ToList();
        return new ProjectionSlide
        {
            Kind = ProjectionSlide.KindTitle,
            Reference = "VAKITENY",
            Text = string.Join("\n", output),
            FontSize = MinBodySize,
            BackgroundImage = BackgroundTitle,
            Paginated = true
        };
    }

    private static bool AddBible(List<ProjectionSlide> slides, string reference, BibleDatabase bible)
    {
        if (string.IsNullOrWhiteSpace(reference)) return false;

        var parsed = BibleRefParser.Parse(reference);
        if (parsed is null) return false;

        var resolved = bible.ResolveParsedReference(parsed);
        if (resolved.Verses.Count == 0) return false;

        var fullName = bible.FindBook(parsed.BookNumber)?.LongName;
        if (string.IsNullOrWhiteSpace(fullName))
            fullName = resolved.Reference.Split(' ').FirstOrDefault() ?? parsed.BookName;
        var spec = SpecFromResolved(resolved);
        var label = string.IsNullOrWhiteSpace(spec) ? fullName : $"{fullName} {spec}";
        slides.AddRange(FromVerses(resolved.Verses, label));
        return true;
    }

    private static void AddBibleNode(
        List<ProjectionSlide> slides, LitNode node, BibleDatabase bible)
    {
        var refs = node.BibleRefs;

        // Plusieurs lectures : diapositive récapitulative « VAKITENY » d'abord.
        if (refs.Count > 1)
        {
            var lines = new List<string> { "VAKITENY" };
            foreach (var r in refs)
            {
                var parsed = BibleRefParser.Parse(r.Reading);
                var resolved = parsed is null ? null : bible.ResolveParsedReference(parsed);
                string label;
                if (resolved is not null && resolved.Verses.Count > 0)
                {
                    var full = BookFullName(r, parsed!.BookNumber, bible);
                    var spec = SpecFromResolved(resolved);
                    label = string.IsNullOrWhiteSpace(spec) ? full : $"{full} {spec}";
                }
                else
                {
                    label = r.Display;
                }
                lines.Add(label);
            }
            slides.Add(MakeRecapSlide(lines));
        }

        var added = false;
        foreach (var r in refs)
            added |= AddBible(slides, r.Reading, bible);

        if (added) return;

        if (!string.IsNullOrWhiteSpace(node.DisplayTitle))
            slides.Add(MakeTitleSlide(node.DisplayTitle, ""));
        var fallback = string.Join(" · ", refs.Select(r => r.Display));
        if (!string.IsNullOrWhiteSpace(fallback))
            AddTextFlow(slides, TokensOf(fallback), ProjectionSlide.KindText, node.DisplayTitle);
    }

    private static string BookFullName(LitBibleRef r, int? bookNumber, BibleDatabase bible)
    {
        var name = (r.Book ?? "").Trim();
        var number = bookNumber ?? r.BookNumber ?? BibleRefParser.ResolveBookNumber(name);
        if (number is not null)
        {
            var full = bible.FindBook(number.Value)?.LongName;
            if (!string.IsNullOrWhiteSpace(full)) return full!;
        }
        return name;
    }

    private static string SpecFromResolved(ResolvedReading resolved)
    {
        var text = (resolved.Reference ?? "").Trim();
        var index = text.IndexOf(' ');
        return index > 0 ? text[(index + 1)..].Trim() : "";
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
            slides.Add(MakeTitleSlide(reference ?? "", "Hira"));
            return;
        }

        var category = WorshipDatabase.NormalizeCategory(string.Join(" ", parts[..^1]));
        if (!cache.TryGetValue(category, out var songs))
        {
            songs = worship.GetSongs(category);
            cache[category] = songs;
        }

        var song = songs.FirstOrDefault(s => s.Number == number);
        if (song is null)
        {
            slides.Add(MakeTitleSlide($"{category} {number}", "Hira"));
            return;
        }

        var verses = worship.GetSongVerses(song.Id);
        if (verses.Count == 0)
        {
            slides.Add(SongTitleSlide(category, number,
                stanzas ?? new List<int>(), $"{category} {number}"));
            if (!string.IsNullOrWhiteSpace(song.FirstVerse))
                AddTextFlow(slides, TokensOf(song.FirstVerse),
                    ProjectionSlide.KindSong, $"{category} {number}");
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
            slides.Add(MakeTitleSlide(target.Length > 0 ? target : "Fanekem-pinoana", ""));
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
