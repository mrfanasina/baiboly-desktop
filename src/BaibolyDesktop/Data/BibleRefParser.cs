using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace BaibolyDesktop.Data;

/// <summary>
/// Portage de com.fa.baiboly.data.parser.BibleRefParser.
///
/// Parseur UNIQUE et centralisé des livres et références bibliques :
///  - résolution d'un nom/acronyme ("Jak" -> 59, jamais "Mpanjaka"),
///  - références complètes ("Heb11,1", "Jao 3:16", "2 Petera 3,1 - 10",
///    "Asan'ny Apostoly 7:54-8:1"),
///  - listes de versets discrets ("Lio 2:39b,42,44").
///
/// Même table d'alias que le mobile ⇒ les références affichées et
/// échangées entre les deux applications restent identiques.
/// </summary>
public static class BibleRefParser
{
    // =====================================================
    // TABLE DES LIVRES (numéro canonique + acronymes)
    // =====================================================
    // mg = acronyme officiel affiché (bible_books.mg).
    // Les alias sont normalisés (casse, accents, espaces, points,
    // apostrophes supprimés). La correspondance EXACTE prime toujours.
    private static readonly string[][] Books =
    {
        new[] { "1",  "Gen",  "Genesisy" },
        new[] { "2",  "Eks",  "Eksodosy", "Exo", "Ex", "Eksod" },
        new[] { "3",  "Lev",  "Levitikosy" },
        new[] { "4",  "Nom",  "Nomery", "Nomre", "Nomb" },
        new[] { "5",  "Deo",  "Deoteronomia", "Deu", "Deut" },
        new[] { "6",  "Jos",  "Josoa", "Josue" },
        new[] { "7",  "Mpits", "Mpitsara", "Jug" },
        new[] { "8",  "Rot",  "Rota", "Rut", "Ruth" },
        new[] { "9",  "1Sam", "1 Samoela", "1Samoela", "1S", "1Sa" },
        new[] { "10", "2Sam", "2 Samoela", "2Samoela", "2S", "2Sa" },
        new[] { "11", "1Mpa", "1 Mpanjaka", "1Mpanjaka", "1Roi", "1Rois", "1R", "1Kin" },
        new[] { "12", "2Mpa", "2 Mpanjaka", "2Mpanjaka", "2Roi", "2Rois", "2R", "2Kin" },
        new[] { "13", "1Tan", "1 Tantara", "1Tantara", "1Chr", "1Chroniques", "1Ch", "1Par" },
        new[] { "14", "2Tan", "2 Tantara", "2Tantara", "2Chr", "2Chroniques", "2Ch", "2Par" },
        new[] { "15", "Ezr",  "Ezra", "Esd" },
        new[] { "16", "Neh",  "Nehemia", "Ne" },
        new[] { "17", "Est",  "Estera", "Esth" },
        new[] { "18", "Job",  "Joba" },
        new[] { "19", "Sal",  "Salamo", "Ps", "Psa", "Psal", "Psaume", "Psaumes" },
        new[] { "20", "Oha",  "Ohabolana", "Pro", "Prov", "Pr" },
        new[] { "21", "Mpito", "Mpitoriteny", "Ecc", "Eccl", "Ec" },
        new[] { "22", "Ton",  "Tononkira", "Can", "Cant" },
        new[] { "23", "Isa",  "Isaia", "Esa", "Es" },
        new[] { "24", "Jer",  "Jeremia" },
        new[] { "25", "Fit",  "Fitomaniana", "Lam" },
        new[] { "26", "Eze",  "Ezekiela", "Ezek" },
        new[] { "27", "Dan",  "Daniela", "Dn" },
        new[] { "28", "Hos",  "Hosea", "Os" },
        new[] { "29", "Joe",  "Joela", "Joel" },
        new[] { "30", "Amo",  "Amosa", "Am", "Amos" },
        new[] { "31", "Oba",  "Obadia", "Abd", "Ob" },
        new[] { "32", "Jon",  "Jona", "Jonas" },
        new[] { "33", "Mik",  "Mika", "Mic", "Mi" },
        new[] { "34", "Nah",  "Nahoma", "Na" },
        new[] { "35", "Hab",  "Habakoka" },
        new[] { "36", "Zef",  "Zefania", "Sop", "So" },
        new[] { "37", "Hag",  "Hagay", "Agg", "Ag" },
        new[] { "38", "Zak",  "Zakaria", "Zac", "Zc" },
        new[] { "39", "Mal",  "Malakia" },
        new[] { "40", "Mat",  "Matio", "Mt", "Matt" },
        new[] { "41", "Mar",  "Marka", "Mc", "Mk", "Marc" },
        new[] { "42", "Lio",  "Lioka", "Luc", "Lc", "Luk", "Luke" },
        new[] { "43", "Jao",  "Jaona", "Jea", "Jn", "Joh", "John", "Jean" },
        new[] { "44", "Asa",  "Asan'ny Apostoly", "Asanny Apostoly", "Act", "Ac", "Actes" },
        new[] { "45", "Rom",  "Romana", "Rm", "Romains" },
        new[] { "46", "1Kor", "1 Korintiana", "1Korintiana", "1Corinthiens", "1Cor", "1Co", "1 Cor" },
        new[] { "47", "2Kor", "2 Korintiana", "2Korintiana", "2Corinthiens", "2Cor", "2Co", "2 Cor" },
        new[] { "48", "Gal",  "Galatiana", "Ga" },
        new[] { "49", "Efe",  "Efesiana", "Eph", "Ep" },
        new[] { "50", "Fili", "Filipiana", "Phili", "Phil", "Ph" },
        new[] { "51", "Kol",  "Kolosiana", "Col", "Coloss" },
        new[] { "52", "1Tes", "1 Tesalonianina", "1Tesalonianina", "1Tesaloniana", "1 Tesaloniana", "Tesaloniana", "1The", "1Th", "1 Thess" },
        new[] { "53", "2Tes", "2 Tesalonianina", "2Tesalonianina", "2Tesaloniana", "2 Tesaloniana", "2The", "2Th", "2 Thess" },
        new[] { "54", "1Tim", "1 Timoty", "1Timoty", "1Ti" },
        new[] { "55", "2Tim", "2 Timoty", "2Timoty", "2Ti" },
        new[] { "56", "Tit",  "Titosy", "Tite" },
        new[] { "57", "File", "Filemona", "Phile", "Phlm" },
        new[] { "58", "Heb",  "Hebreo", "He" },
        new[] { "59", "Jak",  "Jakoba", "Jac", "Jam", "James" },
        new[] { "60", "1Pet", "1 Petera", "1Petera", "1Pierre", "1Pie", "1P" },
        new[] { "61", "2Pet", "2 Petera", "2Petera", "2Pierre", "2Pie", "2P" },
        new[] { "62", "1Jao", "1 Jaona", "1Jaona", "1Jean", "1Jea", "1Jn", "1Joh" },
        new[] { "63", "2Jao", "2 Jaona", "2Jaona", "2Jean", "2Jea", "2Jn", "2Joh" },
        new[] { "64", "3Jao", "3 Jaona", "3Jaona", "3Jean", "3Jea", "3Jn", "3Joh" },
        new[] { "65", "Jod",  "Joda", "Jud", "Jude" },
        new[] { "66", "Apo",  "Apokalypsy", "Ap", "Rev", "Reve", "Apoc" },
    };

    private static readonly Dictionary<string, int> AliasMap = BuildAliasMap();

    private static Dictionary<string, int> BuildAliasMap()
    {
        var map = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var book in Books)
        {
            var number = int.Parse(book[0], CultureInfo.InvariantCulture);
            for (var i = 1; i < book.Length; i++)
            {
                var key = BookKey(book[i]);
                if (key.Length > 0 && !map.ContainsKey(key)) map[key] = number;
            }
        }
        return map;
    }

    // =====================================================
    // NORMALISATION
    // =====================================================

    /// <summary>
    /// Clé normalisée : minuscules, accents retirés, apostrophes/espaces/
    /// points/tirets/virgules supprimés.
    /// </summary>
    private static string BookKey(string? raw)
    {
        if (string.IsNullOrEmpty(raw)) return "";
        var normalized = raw.ToLowerInvariant().Normalize(NormalizationForm.FormD);
        var sb = new StringBuilder(normalized.Length);
        foreach (var c in normalized)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark) continue;
            if (c is '\'' or '’' or '-' or ' ' or '.' or ',') continue;
            sb.Append(c);
        }
        return sb.ToString();
    }

    // =====================================================
    // RÉSOLUTION D'UN NOM DE LIVRE
    // =====================================================

    private static readonly Regex LeadingRoman = new(
        @"^\s*(III|II|I)\s+(?=[A-Za-zÀ-ÿ])", RegexOptions.Compiled);

    /// <summary>Numéro canonique (1..66) ou null si inconnu.</summary>
    public static int? ResolveBookNumber(string? raw)
    {
        if (raw is null) return null;

        // 0) Préfixe romain en tête ("I Jao", "II Kor", "III Jao").
        var roman = LeadingRoman.Match(raw);
        if (roman.Success && roman.Index == 0)
        {
            var rest = raw[roman.Length..].Trim();
            if (rest.Length > 0)
            {
                var viaRoman = ResolveBookNumber(roman.Groups[1].Length + " " + rest);
                if (viaRoman is not null) return viaRoman;
            }
        }

        var key = BookKey(raw);
        if (key.Length == 0) return null;

        // 1) Alias exact (acronyme ou nom long).
        if (AliasMap.TryGetValue(key, out var exact)) return exact;

        // 2) Fallback tolérant : préfixe unique ("hebre" -> Hebreo).
        int? prefixMatch = null;
        foreach (var entry in AliasMap)
        {
            if (!entry.Key.StartsWith(key, StringComparison.Ordinal)) continue;
            if (prefixMatch is not null && prefixMatch != entry.Value) return null;
            prefixMatch = entry.Value;
        }
        return prefixMatch;
    }

    // =====================================================
    // PARSING D'UNE RÉFÉRENCE COMPLÈTE
    // =====================================================

    /// <summary>Résultat du parsing d'une référence.</summary>
    public sealed class ParsedRef
    {
        public string BookName { get; set; } = "";
        public int BookNumber { get; set; }
        public int StartChapter { get; set; }
        public int StartVerse { get; set; }
        public int EndChapter { get; set; }
        public int EndVerse { get; set; }
        public bool HasNumbers { get; set; }

        /// <summary>Versets discrets d'un même chapitre ("Lio 2:39b,42,44").</summary>
        public List<int>? DiscreteVerses { get; set; }

        /// <summary>Lettres d'affichage ("b", "a"...), index parallèle.</summary>
        public List<string?>? DiscreteLetters { get; set; }

        /// <summary>Libellé normalisé ("Sal 117", "2Pet 3:1-10").</summary>
        public string Display => Format(this);
    }

    // Préfixe arabe en tête de référence : "1 Kor 13:4", "2Sam 1:1"...
    private static readonly Regex LeadingArabic = new(
        @"^\s*([1-3])(?!\d)\s*", RegexOptions.Compiled);

    // "11.1" | "11" | "3.16-17" | "7.54-8.1" | "3-4"...
    private static readonly Regex TailPattern = new(
        @"(\d+)" +
        @"(?:\s*[:.]\s*(\d+))?" +
        @"(?:\s*-\s*(\d+)" +
        @"(?:\s*[:.]\s*(\d+))?" +
        @")?", RegexOptions.Compiled);

    /// <summary>
    /// Extrait le nom de livre + les nombres d'une référence libre.
    /// Accepte ":", ".", ",", les nombres collés au livre ("Heb11,1"),
    /// les tirets – — et les plages de chapitres ("Jao 3-4").
    /// </summary>
    public static ParsedRef? Parse(string? input)
    {
        if (string.IsNullOrWhiteSpace(input)) return null;
        var s = input.Trim();

        // Forme liste discrète, testée AVANT la normalisation ',' -> '.'
        var discrete = TryParseDiscreteList(s);
        if (discrete is not null) return discrete;

        s = s.Replace('\u2013', '-').Replace('\u2014', '-');

        // Forme du site : "Sal. 108. 1. 4" (chapitre. début. fin.)
        // → "Sal. 108:1-4", avant la conversion des virgules.
        s = Regex.Replace(s, @"(\d+)\s*\.\s*(\d+)\s*\.\s*(\d+)", "$1:$2-$3");

        s = s.Replace(',', '.');
        s = Regex.Replace(s, @"([A-Za-zÀ-ÿ'])(\d)", "$1 $2");

        // Préfixe de livre multiple ("1 Kor", "II Sam") consommé à part.
        int? prefix = null;
        var arabic = LeadingArabic.Match(s);
        if (arabic.Success && arabic.Index == 0)
        {
            prefix = arabic.Groups[1].Value[0] - '0';
            s = s[arabic.Length..];
        }
        else
        {
            var roman = LeadingRoman.Match(s);
            if (roman.Success && roman.Index == 0)
            {
                prefix = roman.Groups[1].Length;
                s = s[roman.Length..];
            }
        }

        // Sépare le texte du livre de la queue numérique.
        var firstDigit = -1;
        for (var i = 0; i < s.Length; i++)
        {
            if (char.IsDigit(s[i])) { firstDigit = i; break; }
        }
        var bookText = firstDigit >= 0 ? s[..firstDigit] : s;
        var tail = firstDigit >= 0 ? s[firstDigit..] : "";

        var number = ResolveBookText(prefix, bookText);
        if (number is null) return null;
        return BuildReading(number.Value, bookText, tail);
    }

    /// <summary>
    /// Résout le livre parmi les sous-chaînes de tokens (tolère des mots
    /// parasites avant/après), avec le préfixe numérique réinjecté.
    /// </summary>
    private static int? ResolveBookText(int? prefix, string bookText)
    {
        var trimmed = bookText.Trim();
        if (trimmed.Length == 0) return null;
        var tokens = trimmed.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);

        for (var startIdx = 0; startIdx < tokens.Length; startIdx++)
        {
            for (var endIdx = tokens.Length - 1; endIdx >= startIdx; endIdx--)
            {
                var candidate = string.Join(' ', tokens, startIdx, endIdx - startIdx + 1);
                if (prefix is not null)
                {
                    var n = ResolveBookNumber(prefix + candidate);
                    if (n is not null) return n;
                    n = ResolveBookNumber(prefix + " " + candidate);
                    if (n is not null) return n;
                }
                var resolved = ResolveBookNumber(candidate);
                if (resolved is not null) return resolved;
            }
        }
        return null;
    }

    /// <summary>
    /// Livres à UN SEUL chapitre : "Jod 17-23" = "Jod 1:17-23".
    /// </summary>
    private static bool IsSingleChapterBook(int bookNumber) =>
        bookNumber is 31 or 57 or 63 or 64 or 65; // Oba, File, 2Jao, 3Jao, Jod

    private static ParsedRef BuildReading(int bookNumber, string? bookName, string? tail)
    {
        var parsed = new ParsedRef
        {
            BookNumber = bookNumber,
            BookName = bookName?.Trim() ?? "",
            StartChapter = 1,
            StartVerse = 1,
            EndChapter = 1,
            EndVerse = 999,
            HasNumbers = false
        };

        if (string.IsNullOrEmpty(tail)) return parsed;
        var m = TailPattern.Match(tail);
        if (!m.Success) return parsed;

        parsed.HasNumbers = true;
        parsed.StartChapter = int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture);
        parsed.EndChapter = parsed.StartChapter;
        parsed.EndVerse = 999;

        if (m.Groups[2].Success)
        {
            // "chapitre.verset[-...]"
            parsed.StartVerse = int.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture);
            parsed.EndVerse = parsed.StartVerse;

            if (m.Groups[3].Success)
            {
                var n3 = int.Parse(m.Groups[3].Value, CultureInfo.InvariantCulture);
                if (m.Groups[4].Success)
                {
                    parsed.EndChapter = n3;
                    parsed.EndVerse = int.Parse(m.Groups[4].Value, CultureInfo.InvariantCulture);
                }
                else
                {
                    parsed.EndVerse = n3;
                }
            }
        }
        else if (m.Groups[3].Success)
        {
            // "chapitre-chapitre" (chapitres entiers)
            parsed.EndChapter = int.Parse(m.Groups[3].Value, CultureInfo.InvariantCulture);
        }

        // Livres à un seul chapitre : sans ":", les nombres sont des versets.
        if (IsSingleChapterBook(bookNumber) && !m.Groups[2].Success)
        {
            var v1 = parsed.StartChapter;
            var v2 = parsed.EndChapter;
            if (v1 > 1 || v2 != v1)
            {
                parsed.StartChapter = 1;
                parsed.EndChapter = 1;
                parsed.StartVerse = v1;
                parsed.EndVerse = v2;
            }
        }
        return parsed;
    }

    // =====================================================
    // LISTE DE VERSETS DISCRETS : "Lio 2:39b,42,44"
    // =====================================================

    private static readonly Regex DiscreteItem = new(
        @"^(\d+)([a-zA-Z])?(?:\s*-\s*(\d+)(?:[a-zA-Z])?)?$", RegexOptions.Compiled);

    /// <summary>Détecte la forme "Lio 2:39b,42,44" sur la chaîne brute.</summary>
    public static ParsedRef? TryParseDiscreteList(string s)
    {
        var colon = s.IndexOf(':');
        if (colon < 0) return null;

        var chap = ChapterBeforeColon.Match(s[..colon].Trim());
        if (!chap.Success) return null;

        var listPart = s[(colon + 1)..].Trim();
        if (!IsListBody(listPart)) return null;

        var bookNumber = ResolveBookText(null, chap.Groups[1].Value);
        if (bookNumber is null) return null;

        var parsed = new ParsedRef
        {
            BookNumber = bookNumber.Value,
            BookName = chap.Groups[1].Value.Trim(),
            HasNumbers = true,
            DiscreteVerses = new List<int>(),
            DiscreteLetters = new List<string?>()
        };

        foreach (var raw in listPart.Split(','))
        {
            var item = DiscreteItem.Match(raw.Trim());
            if (!item.Success) return null;

            var n1 = int.Parse(item.Groups[1].Value, CultureInfo.InvariantCulture);
            var letter = item.Groups[2].Success ? item.Groups[2].Value : null;
            var n2 = item.Groups[3].Success
                ? int.Parse(item.Groups[3].Value, CultureInfo.InvariantCulture)
                : n1;
            if (n2 < n1) (n1, n2) = (n2, n1);

            for (var n = n1; n <= n2; n++)
            {
                parsed.DiscreteVerses.Add(n);
                parsed.DiscreteLetters.Add(n == n1 ? letter : null);
            }
        }

        if (parsed.DiscreteVerses.Count == 0) return null;

        parsed.StartChapter = int.Parse(chap.Groups[2].Value, CultureInfo.InvariantCulture);
        parsed.EndChapter = parsed.StartChapter;
        parsed.StartVerse = parsed.DiscreteVerses[0];
        parsed.EndVerse = parsed.DiscreteVerses[^1];
        return parsed;
    }

    /// <summary>Chapitre + ':' + liste (items n, nb, n-nb...) matchée en entier.</summary>
    private static bool IsListBody(string listPart)
    {
        if (string.IsNullOrEmpty(listPart)) return false;

        var hasComma = listPart.Contains(',');
        // Un item seul n'est accepté que s'il porte une lettre ("39b") :
        // "3:16" et "3:16-17" gardent sinon leur sens classique.
        if (!hasComma && !Regex.IsMatch(listPart, @".*\d[a-zA-Z].*")) return false;

        foreach (var item in listPart.Split(','))
        {
            if (!DiscreteItem.IsMatch(item.Trim())) return false;
        }
        return true;
    }

    private static readonly Regex ChapterBeforeColon = new(
        @"^(.*?)(\d+)\s*$", RegexOptions.Compiled);

    /// <summary>
    /// Référence normalisée affichable : "Heb 11:1", "Jao 3:16-17",
    /// "1Kor 13:4-7", "Jao 3-4", "Sal 66", "Lio 2:39b,42,44".
    /// </summary>
    public static string Format(ParsedRef? reference)
    {
        if (reference is null) return "";

        var sb = new StringBuilder(ShortNameOf(reference.BookNumber))
            .Append(' ')
            .Append(reference.StartChapter);

        if (reference.EndVerse >= 999)
        {
            if (reference.EndChapter != reference.StartChapter)
                sb.Append('-').Append(reference.EndChapter);
        }
        else
        {
            sb.Append(':').Append(reference.StartVerse);
            if (reference.EndChapter != reference.StartChapter)
                sb.Append('-').Append(reference.EndChapter).Append(':').Append(reference.EndVerse);
            else if (reference.EndVerse != reference.StartVerse)
                sb.Append('-').Append(reference.EndVerse);
        }

        // Forme liste explicite ("Lio 2:39b,42,44", lettres conservées).
        if (reference.DiscreteVerses is { Count: > 0 })
        {
            sb = new StringBuilder(ShortNameOf(reference.BookNumber))
                .Append(' ')
                .Append(reference.StartChapter)
                .Append(':');
            for (var i = 0; i < reference.DiscreteVerses.Count; i++)
            {
                if (i > 0) sb.Append(',');
                sb.Append(reference.DiscreteVerses[i]);
                var letter = reference.DiscreteLetters?.ElementAtOrDefault(i);
                if (letter is not null) sb.Append(letter);
            }
        }
        return sb.ToString();
    }

    /// <summary>Acronyme officiel affiché ("Jao", "1Kor"...) pour un numéro.</summary>
    public static string ShortNameOf(int bookNumber)
    {
        foreach (var book in Books)
        {
            if (int.Parse(book[0], CultureInfo.InvariantCulture) == bookNumber) return book[1];
        }
        return bookNumber.ToString(CultureInfo.InvariantCulture);
    }
}
