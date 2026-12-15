using System.Text.RegularExpressions;
using BaibolyDesktop.Models;
using Microsoft.Data.Sqlite;

namespace BaibolyDesktop.Data;

/// <summary>
/// Portage de com.fa.baiboly.data.DatabaseHelper + BibleRepository.
///
/// Stratégie DB : on utilise LE MÊME FICHIER SQLite que le mobile
/// (baiboly_mg.db, pré-rempli dans app/src/main/assets/). Pas de migration
/// de SGBD, pas de Mapping OO (Room/EF) : les requêtes SQL sont les
/// mêmes que côté Java, donc mêmes données et mêmes entités.
///
/// Emplacement attendu : data/baiboly_mg.db à côté du programme.
/// </summary>
public class BibleDatabase
{
    private readonly string _dbPath;

    public BibleDatabase(string? dbPath = null)
    {
        _dbPath = dbPath ?? DefaultPath;
    }

    /// <summary>
    /// Résolution du chemin : data/baiboly_mg.db à côté de l'exécutable,
    /// sinon data/baiboly_mg.db 3 niveaux au-dessus (mode `dotnet run`
    /// depuis src/BaibolyDesktop).
    /// </summary>
    public static string DefaultPath
    {
        get
        {
            var baseDir = AppContext.BaseDirectory;
            var candidates = new[]
            {
                Path.Combine(baseDir, "data", "baiboly_mg.db"),
                // `dotnet run` depuis src/BaibolyDesktop : la racine du dépôt
                // est 4 niveaux au-dessus de bin/Debug/net9.0.
                Path.GetFullPath(Path.Combine(baseDir, "..", "..", "..", "..", "data", "baiboly_mg.db")),
                Path.GetFullPath(Path.Combine(baseDir, "..", "..", "..", "data", "baiboly_mg.db"))
            };
            foreach (var candidate in candidates)
            {
                if (File.Exists(candidate)) return candidate;
            }
            return candidates[0]; // n'existe pas encore → message d'aide dans l'UI
        }
    }

    public bool Exists => File.Exists(_dbPath);

    /// <summary>
    /// Annotations (mots annotés) d'un verset, depuis la table
    /// bible_annotations (positions dans le texte tel qu'en base).
    /// </summary>
    public List<Annotation> GetAnnotationsForVerse(long verseId)
    {
        var result = new List<Annotation>();
        if (verseId <= 0) return result;
        try
        {
            using var db = Open();
            var cmd = db.CreateCommand();
            cmd.CommandText = """
                SELECT id, word, annotation, start_position, end_position
                FROM bible_annotations
                WHERE verse_id = $verseId
                ORDER BY start_position ASC
                """;
            cmd.Parameters.AddWithValue("$verseId", verseId);
            using var reader = cmd.ExecuteReader();
            while (reader.Read())
            {
                result.Add(new Annotation
                {
                    Id = reader.IsDBNull(0) ? 0 : reader.GetInt32(0),
                    Word = reader.IsDBNull(1) ? "" : reader.GetString(1),
                    Text = reader.IsDBNull(2) ? "" : reader.GetString(2),
                    StartPosition = reader.IsDBNull(3) ? 0 : reader.GetInt32(3),
                    EndPosition = reader.IsDBNull(4) ? 0 : reader.GetInt32(4)
                });
            }
        }
        catch { }
        return result;
    }

    private SqliteConnection Open()
    {
        var connection = new SqliteConnection($"Data Source={_dbPath}");
        connection.Open();
        return connection;
    }

    /// <summary>Limite les langues acceptées (protection contre l'injection SQL).</summary>
    private static string SanitizeLang(string lang) => lang switch
    {
        "mg" => "mg",
        "fr" => "fr",
        "en" => "en",
        _ => "mg"
    };

    // =========================
    // BOOKS — miroir de BibleRepository.getBooks(testament, lang)
    // =========================
    public List<Book> GetBooks(string testament, string lang = "mg")
    {
        lang = SanitizeLang(lang);

        using var db = Open();
        var cmd = db.CreateCommand();
        cmd.CommandText = $"""
            SELECT b.numero AS id,
                   b.{lang}  AS short_name,
                   f.{lang}  AS long_name,
                   s.color   AS color
            FROM bible_books b
            JOIN bible_sections s ON b.section_id = s.id
            LEFT JOIN bible_books_full f ON b.numero = f.numero
            WHERE s.testament = $testament
            ORDER BY b.numero
            """;
        cmd.Parameters.AddWithValue("$testament", testament);

        var books = new List<Book>();
        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            books.Add(new Book
            {
                Id = reader.GetInt32(0),
                ShortName = reader.IsDBNull(1) ? "" : reader.GetString(1),
                LongName = reader.IsDBNull(2) ? "" : reader.GetString(2),
                Color = reader.IsDBNull(3) ? "" : reader.GetString(3)
            });
        }
        return books;
    }

    /// <summary>Tous les livres, AT + NT concaténés dans l'ordre canonique.</summary>
    public List<Book> GetAllBooks(string lang = "mg")
    {
        var at = GetBooks("AT", lang);
        at.AddRange(GetBooks("NT", lang));
        return at;
    }

    // =========================
    // CHAPTERS — miroir de BibleRepository.getChapters(bookId)
    // =========================
    public List<Chapter> GetChapters(int bookId)
    {
        using var db = Open();
        var cmd = db.CreateCommand();
        cmd.CommandText = """
            SELECT chapter, COUNT(verse)
            FROM bible_verses
            WHERE book_number = $bookId
            GROUP BY chapter
            ORDER BY chapter
            """;
        cmd.Parameters.AddWithValue("$bookId", bookId);

        var chapters = new List<Chapter>();
        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            chapters.Add(new Chapter
            {
                BookId = bookId,
                Number = reader.GetInt32(0),
                VerseCount = reader.GetInt32(1)
            });
        }
        return chapters;
    }

    // =========================
    // VERSES — miroir de BibleRepository.getVerses(bookId, chapter)
    // =========================
    public List<Verse> GetVerses(int bookId, int chapter)
    {
        using var db = Open();
        var cmd = db.CreateCommand();
        cmd.CommandText = """
            SELECT id, verse, text, title
            FROM bible_verses
            WHERE book_number = $bookId AND chapter = $chapter
            ORDER BY verse
            """;
        cmd.Parameters.AddWithValue("$bookId", bookId);
        cmd.Parameters.AddWithValue("$chapter", chapter);

        var verses = new List<Verse>();
        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            verses.Add(new Verse
            {
                Id = reader.IsDBNull(0) ? 0 : reader.GetInt64(0),
                Number = reader.GetInt32(1),
                Text = reader.IsDBNull(2) ? "" : reader.GetString(2),
                Title = reader.IsDBNull(3) || string.IsNullOrWhiteSpace(reader.GetString(3))
                    ? null
                    : reader.GetString(3)
            });
        }
        return verses;
    }

    // =========================
    // HISTORY — table créée côté mobile par DatabaseHelper
    // =========================
    public void AddHistory(string reading, string type = "bible")
    {
        using var db = Open();
        var cmd = db.CreateCommand();
        cmd.CommandText = """
            CREATE TABLE IF NOT EXISTS history (
                id INTEGER PRIMARY KEY AUTOINCREMENT,
                reading TEXT UNIQUE,
                timestamp INTEGER,
                type TEXT
            );
            INSERT INTO history (reading, timestamp, type)
            VALUES ($reading, $timestamp, $type)
            ON CONFLICT(reading) DO UPDATE SET
                timestamp = excluded.timestamp,
                type = excluded.type;
            """;
        cmd.Parameters.AddWithValue("$reading", reading);
        cmd.Parameters.AddWithValue("$timestamp", DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());
        cmd.Parameters.AddWithValue("$type", type);
        cmd.ExecuteNonQuery();
    }

    public List<History> GetRecentHistory(int limit = 10)
    {
        using var db = Open();
        var cmd = db.CreateCommand();
        cmd.CommandText = """
            SELECT id, reading, timestamp, type
            FROM history
            ORDER BY timestamp DESC
            LIMIT $limit
            """;
        cmd.Parameters.AddWithValue("$limit", limit);

        var items = new List<History>();
        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            items.Add(new History
            {
                Id = reader.GetInt64(0),
                Reading = reader.GetString(1),
                Timestamp = reader.GetInt64(2),
                Type = reader.IsDBNull(3) ? "" : reader.GetString(3)
            });
        }
        return items;
    }

    public void DeleteHistory(long id)
    {
        using var db = Open();
        var cmd = db.CreateCommand();
        cmd.CommandText = "DELETE FROM history WHERE id = $id";
        cmd.Parameters.AddWithValue("$id", id);
        cmd.ExecuteNonQuery();
    }

    public void ClearHistory()
    {
        using var db = Open();
        var cmd = db.CreateCommand();
        cmd.CommandText = "DELETE FROM history";
        cmd.ExecuteNonQuery();
    }

    // =========================
    // LECTURES DU JOUR — miroir de ReadingRepository/ReadingService
    // =========================

    /// <summary>
    /// Référence de la lecture du jour (ex. "Sal 111:1-10"). Si la table
    /// ne contient pas l'année courante, on retombe sur l'année la plus
    /// récente disponible (la base livrée contient 2026).
    /// </summary>
    public string? GetDailyReading(DateOnly date)
    {
        using var db = Open();

        var cmd = db.CreateCommand();
        cmd.CommandText = """
            SELECT rd.verse
            FROM reading_days rd
            JOIN reading_months rm ON rm.id = rd.month_id
            WHERE rm.year = $year AND rm.month_number = $month AND rd.day = $day
            """;
        cmd.Parameters.AddWithValue("$year", date.Year);
        cmd.Parameters.AddWithValue("$month", date.Month);
        cmd.Parameters.AddWithValue("$day", date.Day);
        if (cmd.ExecuteScalar() is string reading) return reading;

        cmd = db.CreateCommand();
        cmd.CommandText = """
            SELECT rd.verse
            FROM reading_days rd
            JOIN reading_months rm ON rm.id = rd.month_id
            WHERE rm.year = (SELECT MAX(year) FROM reading_months)
              AND rm.month_number = $month AND rd.day = $day
            """;
        cmd.Parameters.AddWithValue("$month", date.Month);
        cmd.Parameters.AddWithValue("$day", date.Day);
        return cmd.ExecuteScalar() as string;
    }

    /// <summary>Thème du mois (lohahevitra), en malgache par défaut.</summary>
    public string? GetMonthTheme(DateOnly date, string lang = "mg")
    {
        lang = SanitizeLang(lang);
        using var db = Open();

        var cmd = db.CreateCommand();
        cmd.CommandText = """
            SELECT text FROM themes
            WHERE year = $year AND month = $month AND language = $lang
            """;
        cmd.Parameters.AddWithValue("$year", date.Year);
        cmd.Parameters.AddWithValue("$month", date.Month);
        cmd.Parameters.AddWithValue("$lang", lang);
        if (cmd.ExecuteScalar() is string theme && theme.Length > 0) return theme;

        cmd = db.CreateCommand();
        cmd.CommandText = """
            SELECT theme FROM perikopa_months
            WHERE year = (SELECT MAX(year) FROM perikopa_months) AND month_name = $monthName
            """;
        cmd.Parameters.AddWithValue("$monthName", MalagasyMonth(date.Month));
        return cmd.ExecuteScalar() as string;
    }

    /// <summary>Verset à mémoriser du mois ("Isaia 44:24" …).</summary>
    public string? GetMemoryVerse(DateOnly date)
    {
        using var db = Open();
        var cmd = db.CreateCommand();
        cmd.CommandText = """
            SELECT memory_verse FROM reading_months
            WHERE year = $year AND month_number = $month
            """;
        cmd.Parameters.AddWithValue("$year", date.Year);
        cmd.Parameters.AddWithValue("$month", date.Month);
        if (cmd.ExecuteScalar() is string verse && verse.Length > 0) return verse;

        cmd = db.CreateCommand();
        cmd.CommandText = """
            SELECT memory_verse FROM reading_months
            WHERE year = (SELECT MAX(year) FROM reading_months) AND month_number = $month
            """;
        cmd.Parameters.AddWithValue("$month", date.Month);
        return cmd.ExecuteScalar() as string;
    }

    // =========================
    // PERIKOPA — miroir de PerikopaRepository/PerikopaService
    // =========================

    /// <summary>Pérékopa d'une date précise (date au format yyyy-MM-dd).</summary>
    public PerikopaDay GetPerikopa(DateOnly date)
    {
        var day = new PerikopaDay { Date = date.ToString("yyyy-MM-dd") };
        using var db = Open();

        var cmd = db.CreateCommand();
        cmd.CommandText = """
            SELECT d.name, s.season
            FROM perikopa_days d
            LEFT JOIN liturgical_seasons s ON s.id = d.season_id
            WHERE d.date = $date
            """;
        cmd.Parameters.AddWithValue("$date", day.Date);

        long dayId;
        using (var reader = cmd.ExecuteReader())
        {
            if (!reader.Read())
            {
                day.Name = "Tsy misy perikopa";
                return day;
            }
            day.Name = reader.IsDBNull(0) ? "" : reader.GetString(0);
            day.Season = reader.IsDBNull(1) ? "" : reader.GetString(1);
        }

        cmd = db.CreateCommand();
        cmd.CommandText = "SELECT id FROM perikopa_days WHERE date = $date LIMIT 1";
        cmd.Parameters.AddWithValue("$date", day.Date);
        dayId = (long)(cmd.ExecuteScalar() ?? 0L);

        cmd = db.CreateCommand();
        cmd.CommandText = "SELECT verse FROM perikopa_readings WHERE day_id = $dayId ORDER BY id";
        cmd.Parameters.AddWithValue("$dayId", dayId);
        using (var reader = cmd.ExecuteReader())
        {
            while (reader.Read())
            {
                if (!reader.IsDBNull(0) && !string.IsNullOrWhiteSpace(reader.GetString(0)))
                    day.Readings.Add(reader.GetString(0));
            }
        }
        return day;
    }

    /// <summary>Pérékopa du jour, sinon la plus proche à venir.</summary>
    public PerikopaDay GetTodayOrNextPerikopa(DateOnly date)
    {
        var today = GetPerikopa(date);
        if (today.Readings.Count > 0) return today;

        using var db = Open();
        var cmd = db.CreateCommand();
        cmd.CommandText = """
            SELECT date FROM perikopa_days
            WHERE date >= $date
            ORDER BY date
            LIMIT 1
            """;
        cmd.Parameters.AddWithValue("$date", date.ToString("yyyy-MM-dd"));
        if (cmd.ExecuteScalar() is string next && DateOnly.TryParse(next, out var nextDate))
            return GetPerikopa(nextDate);

        return today;
    }

    // =========================
    // RÉSOLUTION DE RÉFÉRENCE ("Gen 2:4-9", "1 Kor 8:1-7")
    // =========================

    private static readonly Regex ReferencePattern = new(
        @"^(?<book>[1-3]?\s*[^\d\s]+)\s*(?<chapter>\d+)(?:\s*:\s*(?<from>\d+)(?:\s*-\s*(?<to>\d+))?)?$",
        RegexOptions.Compiled);

    public ResolvedReading ResolveReference(string reference)
    {
        var result = new ResolvedReading { Reference = reference?.Trim() ?? "" };
        var match = ReferencePattern.Match(result.Reference);
        if (!match.Success) return result;

        var bookToken = Regex.Replace(match.Groups["book"].Value, @"\s+", "").ToLowerInvariant();
        var chapter = int.Parse(match.Groups["chapter"].Value);
        var from = match.Groups["from"].Success ? int.Parse(match.Groups["from"].Value) : (int?)null;
        var to = match.Groups["to"].Success ? int.Parse(match.Groups["to"].Value) : from;

        using var db = Open();
        var bookCmd = db.CreateCommand();
        bookCmd.CommandText = "SELECT numero FROM bible_books WHERE lower(replace(mg, ' ', '')) = $book LIMIT 1";
        bookCmd.Parameters.AddWithValue("$book", bookToken);
        if (bookCmd.ExecuteScalar() is not long bookId) return result;

        result.BookId = (int)bookId;
        result.Chapter = chapter;

        var cmd = db.CreateCommand();
        cmd.CommandText = from is null
            ? """
              SELECT id, verse, text, title FROM bible_verses
              WHERE book_number = $bookId AND chapter = $chapter
              ORDER BY verse
              """
            : """
              SELECT id, verse, text, title FROM bible_verses
              WHERE book_number = $bookId AND chapter = $chapter
                AND verse >= $from AND verse <= $to
              ORDER BY verse
              """;
        cmd.Parameters.AddWithValue("$bookId", bookId);
        cmd.Parameters.AddWithValue("$chapter", chapter);
        if (from is not null)
        {
            cmd.Parameters.AddWithValue("$from", from.Value);
            cmd.Parameters.AddWithValue("$to", to!.Value);
        }

        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            result.Verses.Add(new Verse
            {
                Id = reader.IsDBNull(0) ? 0 : reader.GetInt64(0),
                Number = reader.GetInt32(1),
                Text = reader.IsDBNull(2) ? "" : reader.GetString(2),
                Title = reader.IsDBNull(3) || string.IsNullOrWhiteSpace(reader.GetString(3))
                    ? null
                    : reader.GetString(3)
            });
        }
        return result;
    }

    // =========================
    // RECHERCHE FTS — table bible_fts (rowid = bible_verses.id)
    // =========================

    public List<SearchResult> Search(string query, int limit = 60)
    {
        var tokens = query.Split(new[] { ' ', '\t', '\n' }, StringSplitOptions.RemoveEmptyEntries);
        if (tokens.Length == 0) return new List<SearchResult>();

        // FTS5 : chaque terme est échappé puis recherché en préfixe, lié par AND.
        var ftsQuery = string.Join(" AND ", tokens.Select(t =>
            "\"" + t.Replace("\"", "\"\"") + "\"*"));

        using var db = Open();
        var cmd = db.CreateCommand();
        cmd.CommandText = """
            SELECT v.book_number, b.mg, v.chapter, v.verse, v.text
            FROM bible_fts f
            JOIN bible_verses v ON v.id = f.rowid
            LEFT JOIN bible_books b ON b.numero = v.book_number
            WHERE bible_fts MATCH $q
            ORDER BY f.rank
            LIMIT $limit
            """;
        cmd.Parameters.AddWithValue("$q", ftsQuery);
        cmd.Parameters.AddWithValue("$limit", limit);

        var results = new List<SearchResult>();
        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            results.Add(new SearchResult
            {
                BookId = reader.GetInt32(0),
                Book = reader.IsDBNull(1) ? "" : reader.GetString(1),
                Chapter = reader.GetInt32(2),
                Number = reader.GetInt32(3),
                Text = reader.IsDBNull(4) ? "" : reader.GetString(4)
            });
        }
        return results;
    }

    // =========================
    // RÉSOLUTION D'UNE RÉFÉRENCE PARSÉE (BibleRefParser)
    // =========================

    /// <summary>Livre par numéro canonique (1..66).</summary>
    public Book? FindBook(int bookNumber)
    {
        using var db = Open();
        var cmd = db.CreateCommand();
        cmd.CommandText = """
            SELECT b.numero, b.mg, f.mg, s.color
            FROM bible_books b
            JOIN bible_sections s ON b.section_id = s.id
            LEFT JOIN bible_books_full f ON b.numero = f.numero
            WHERE b.numero = $numero
            LIMIT 1
            """;
        cmd.Parameters.AddWithValue("$numero", bookNumber);
        using var reader = cmd.ExecuteReader();
        if (!reader.Read()) return null;
        return new Book
        {
            Id = reader.GetInt32(0),
            ShortName = reader.IsDBNull(1) ? "" : reader.GetString(1),
            LongName = reader.IsDBNull(2) ? "" : reader.GetString(2),
            Color = reader.IsDBNull(3) ? "" : reader.GetString(3)
        };
    }

    /// <summary>
    /// Charge les versets d'une référence déjà parsée : plages
    /// multi-chapitres ("Asa 7:54-8:1") et listes de versets discrets
    /// ("Lio 2:39b,42,44" — le verset complet est toujours affiché).
    /// </summary>
    public ResolvedReading ResolveParsedReference(BibleRefParser.ParsedRef reference)
    {
        var result = new ResolvedReading
        {
            Reference = reference.Display,
            BookId = reference.BookNumber,
            Chapter = reference.StartChapter
        };

        using var db = Open();

        if (reference.DiscreteVerses is { Count: > 0 } discrete)
        {
            var cmd = db.CreateCommand();
            cmd.CommandText = """
                SELECT id, verse, text, title FROM bible_verses
                WHERE book_number = $bookId AND chapter = $chapter
                ORDER BY verse
                """;
            cmd.Parameters.AddWithValue("$bookId", reference.BookNumber);
            cmd.Parameters.AddWithValue("$chapter", reference.StartChapter);

            var byNumber = new Dictionary<int, Verse>();
            using (var reader = cmd.ExecuteReader())
            {
                while (reader.Read())
                {
                    var verse = new Verse
                    {
                        Id = reader.IsDBNull(0) ? 0 : reader.GetInt64(0),
                        Number = reader.GetInt32(1),
                        Text = reader.IsDBNull(2) ? "" : reader.GetString(2),
                        Title = reader.IsDBNull(3) || string.IsNullOrWhiteSpace(reader.GetString(3))
                            ? null
                            : reader.GetString(3)
                    };
                    byNumber[verse.Number] = verse;
                }
            }

            foreach (var number in discrete)
            {
                if (byNumber.TryGetValue(number, out var verse)) result.Verses.Add(verse);
            }
            return result;
        }

        var endChapter = reference.EndChapter;
        var endVerse = reference.EndVerse;

        var chapterCmd = db.CreateCommand();
        chapterCmd.CommandText = """
            SELECT id, verse, text, title, chapter FROM bible_verses
            WHERE book_number = $bookId
              AND (
                    (chapter = $startChapter AND chapter = $endChapter
                     AND verse >= $startVerse AND verse <= $endVerse)
                 OR (chapter = $startChapter AND $startChapter < $endChapter
                     AND verse >= $startVerse)
                 OR (chapter > $startChapter AND chapter < $endChapter)
                 OR (chapter = $endChapter AND $endChapter > $startChapter
                     AND verse <= $endVerse)
              )
            ORDER BY chapter, verse
            """;
        chapterCmd.Parameters.AddWithValue("$bookId", reference.BookNumber);
        chapterCmd.Parameters.AddWithValue("$startChapter", reference.StartChapter);
        chapterCmd.Parameters.AddWithValue("$startVerse", reference.StartVerse);
        chapterCmd.Parameters.AddWithValue("$endChapter", endChapter);
        chapterCmd.Parameters.AddWithValue("$endVerse", endVerse);

        using (var reader = chapterCmd.ExecuteReader())
        {
            while (reader.Read())
            {
                result.Verses.Add(new Verse
                {
                    Id = reader.IsDBNull(0) ? 0 : reader.GetInt64(0),
                    Number = reader.GetInt32(1),
                    Text = reader.IsDBNull(2) ? "" : reader.GetString(2),
                    Title = reader.IsDBNull(3) || string.IsNullOrWhiteSpace(reader.GetString(3))
                        ? null
                        : reader.GetString(3)
                });
            }
        }
        return result;
    }

    // =========================
    // CALENDRIER — lectures et perikopa d'un mois / d'une année
    // =========================

    /// <summary>Jour du mois (1..31) -> référence de la lecture du jour.</summary>
    public Dictionary<int, string> GetReadingsForMonth(int year, int month)
    {
        var result = new Dictionary<int, string>();
        try
        {
            using var db = Open();
            var cmd = db.CreateCommand();
            cmd.CommandText = """
                SELECT rd.day, rd.verse
                FROM reading_days rd
                JOIN reading_months rm ON rm.id = rd.month_id
                WHERE rm.year = $year AND rm.month_number = $month
                """;
            cmd.Parameters.AddWithValue("$year", year);
            cmd.Parameters.AddWithValue("$month", month);
            using var reader = cmd.ExecuteReader();
            while (reader.Read())
            {
                if (reader.IsDBNull(1) || string.IsNullOrWhiteSpace(reader.GetString(1))) continue;
                result[reader.GetInt32(0)] = reader.GetString(1);
            }
        }
        catch { }
        return result;
    }

    /// <summary>Jour du mois -> perikopa (nom, saison, lectures).</summary>
    public Dictionary<int, PerikopaDay> GetPerikopaForMonth(int year, int month)
    {
        var result = new Dictionary<int, PerikopaDay>();
        try
        {
            using var db = Open();
            var cmd = db.CreateCommand();
            cmd.CommandText = """
                SELECT d.id, d.date, d.name, COALESCE(s.season, '')
                FROM perikopa_days d
                LEFT JOIN liturgical_seasons s ON s.id = d.season_id
                WHERE d.date LIKE $pattern
                ORDER BY d.date
                """;
            cmd.Parameters.AddWithValue("$pattern", $"{year}-{month:00}-%");

            var days = new List<(long Id, PerikopaDay Day)>();
            using (var reader = cmd.ExecuteReader())
            {
                while (reader.Read())
                {
                    var iso = reader.IsDBNull(1) ? "" : reader.GetString(1);
                    if (!DateOnly.TryParse(iso, out var date)) continue;
                    days.Add((reader.GetInt64(0), new PerikopaDay
                    {
                        Date = iso,
                        Name = reader.IsDBNull(2) ? "" : reader.GetString(2),
                        Season = reader.IsDBNull(3) ? "" : reader.GetString(3)
                    }));
                }
            }

            foreach (var (id, day) in days)
            {
                var readings = db.CreateCommand();
                readings.CommandText = "SELECT verse FROM perikopa_readings WHERE day_id = $id ORDER BY id";
                readings.Parameters.AddWithValue("$id", id);
                using var reader = readings.ExecuteReader();
                while (reader.Read())
                {
                    if (!reader.IsDBNull(0) && !string.IsNullOrWhiteSpace(reader.GetString(0)))
                        day.Readings.Add(reader.GetString(0));
                }
                if (DateOnly.TryParse(day.Date, out var date))
                    result[date.Day] = day;
            }
        }
        catch { }
        return result;
    }

    /// <summary>Saisons liturgiques (bornes ISO) pour teinter le calendrier.</summary>
    public List<(string Season, string Start, string End)> GetSeasons()
    {
        var result = new List<(string, string, string)>();
        try
        {
            using var db = Open();
            var cmd = db.CreateCommand();
            cmd.CommandText = """
                SELECT season, start_date, end_date FROM liturgical_seasons
                WHERE start_date IS NOT NULL AND end_date IS NOT NULL
                ORDER BY start_date
                """;
            using var reader = cmd.ExecuteReader();
            while (reader.Read())
            {
                result.Add((reader.IsDBNull(0) ? "" : reader.GetString(0),
                    reader.IsDBNull(1) ? "" : reader.GetString(1),
                    reader.IsDBNull(2) ? "" : reader.GetString(2)));
            }
        }
        catch { }
        return result;
    }

    /// <summary>Année la plus récente présente dans reading_months.</summary>
    public int GetReadingYear()
    {
        try
        {
            using var db = Open();
            var cmd = db.CreateCommand();
            cmd.CommandText = "SELECT COALESCE(MAX(year), 0) FROM reading_months";
            return Convert.ToInt32(cmd.ExecuteScalar() ?? 0);
        }
        catch { return 0; }
    }

    /// <summary>Lohahevitra par mois ("2026-09" -> thème) pour une année.</summary>
    public Dictionary<string, string> GetLohahevitraForYear(int year)
    {
        var result = new Dictionary<string, string>();
        try
        {
            using var db = Open();
            var cmd = db.CreateCommand();
            cmd.CommandText = """
                SELECT year, month, text FROM themes
                WHERE year = $year AND language = 'mg' AND text IS NOT NULL
                """;
            cmd.Parameters.AddWithValue("$year", year);
            using (var reader = cmd.ExecuteReader())
            {
                while (reader.Read())
                {
                    var key = $"{reader.GetInt32(0)}-{reader.GetInt32(1):00}";
                    result[key] = reader.IsDBNull(2) ? "" : reader.GetString(2);
                }
            }

            if (result.Count == 0)
            {
                cmd = db.CreateCommand();
                cmd.CommandText = """
                    SELECT year, month_name, theme FROM perikopa_months
                    WHERE year = $year AND theme IS NOT NULL
                    """;
                cmd.Parameters.AddWithValue("$year", year);
                using var reader = cmd.ExecuteReader();
                while (reader.Read())
                {
                    var monthName = reader.IsDBNull(1) ? "" : reader.GetString(1);
                    var number = Array.FindIndex(MalagasyMonths,
                        name => string.Equals(name, monthName, StringComparison.OrdinalIgnoreCase)) + 1;
                    if (number <= 0) continue;
                    result[$"{reader.GetInt32(0)}-{number:00}"] =
                        reader.IsDBNull(2) ? "" : reader.GetString(2);
                }
            }
        }
        catch { }
        return result;
    }

    private static readonly string[] MalagasyMonths =
    {
        "Janoary", "Febroary", "Martsa", "Aprily", "May", "Jona",
        "Jolay", "Aogositra", "Septambra", "Oktobra", "Novambra", "Desambra"
    };

    public static string MalagasyMonthName(int month) =>
        month is >= 1 and <= 12 ? MalagasyMonths[month - 1] : "";

    private static string MalagasyMonth(int month) => month switch
    {
        1 => "Janoary", 2 => "Febroary", 3 => "Martsa", 4 => "Aprily",
        5 => "May", 6 => "Jona", 7 => "Jolay", 8 => "Aogositra",
        9 => "Septambra", 10 => "Oktobra", 11 => "Novambra", 12 => "Desambra",
        _ => ""
    };
}
