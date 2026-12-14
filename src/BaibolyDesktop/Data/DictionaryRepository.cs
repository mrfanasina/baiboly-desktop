using BaibolyDesktop.Models;
using Microsoft.Data.Sqlite;

namespace BaibolyDesktop.Data;

/// <summary>
/// Portage de com.fa.baiboly.data.dictionary.DictionaryService : recherche
/// des fiches (bible_dictionary), alias et occurrences dans les versets
/// (dictionary_links). Même fichier baiboly_mg.db que le mobile.
/// </summary>
public class DictionaryRepository
{
    private readonly string _path;

    public DictionaryRepository(string? dbPath = null) =>
        _path = dbPath ?? BibleDatabase.DefaultPath;

    private SqliteConnection Open()
    {
        var connection = new SqliteConnection($"Data Source={_path}");
        connection.Open();
        return connection;
    }

    private const string SelectEntry =
        "SELECT id, headword, headword_norm, qualifier, definition FROM bible_dictionary ";

    public bool Exists => File.Exists(_path);

    public List<DictionaryEntry> GetAll(int limit = 400)
    {
        try
        {
            using var db = Open();
            var cmd = db.CreateCommand();
            cmd.CommandText = SelectEntry +
                "ORDER BY headword_norm COLLATE NOCASE LIMIT $limit";
            cmd.Parameters.AddWithValue("$limit", limit);
            return ReadEntries(cmd);
        }
        catch { return new List<DictionaryEntry>(); }
    }

    /// <summary>Recherche exacte puis préfixe puis « contient ».</summary>
    public List<DictionaryEntry> Search(string? query, int limit = 80)
    {
        var normalized = Normalize(query);
        if (normalized.Length == 0) return new List<DictionaryEntry>();

        try
        {
            using var db = Open();
            var cmd = db.CreateCommand();
            var escaped = EscapeLike(normalized);
            cmd.CommandText = SelectEntry + """
                WHERE headword_norm LIKE $contains ESCAPE '\'
                   OR LOWER(headword) LIKE $contains ESCAPE '\'
                ORDER BY CASE
                    WHEN headword_norm = $exact THEN 0
                    WHEN headword_norm LIKE $prefix ESCAPE '\' THEN 1
                    ELSE 2 END,
                    headword_norm COLLATE NOCASE
                LIMIT $limit
                """;
            cmd.Parameters.AddWithValue("$contains", "%" + escaped + "%");
            cmd.Parameters.AddWithValue("$exact", normalized);
            cmd.Parameters.AddWithValue("$prefix", escaped + "%");
            cmd.Parameters.AddWithValue("$limit", limit);
            return ReadEntries(cmd);
        }
        catch { return new List<DictionaryEntry>(); }
    }

    public DictionaryEntry? GetById(int id)
    {
        try
        {
            using var db = Open();
            var cmd = db.CreateCommand();
            cmd.CommandText = SelectEntry + "WHERE id = $id";
            cmd.Parameters.AddWithValue("$id", id);
            using var reader = cmd.ExecuteReader();
            return reader.Read() ? ReadEntry(reader) : null;
        }
        catch { return null; }
    }

    /// <summary>Fiche correspondant exactement à un mot ou à un alias.</summary>
    public int? FindIdByHeadword(string? raw)
    {
        var normalized = Normalize(raw);
        if (normalized.Length == 0) return null;

        try
        {
            using var db = Open();
            var cmd = db.CreateCommand();
            cmd.CommandText = "SELECT id FROM bible_dictionary WHERE headword_norm = $norm LIMIT 1";
            cmd.Parameters.AddWithValue("$norm", normalized);
            if (cmd.ExecuteScalar() is long id) return (int)id;

            cmd = db.CreateCommand();
            cmd.CommandText = "SELECT dict_id FROM dictionary_aliases WHERE alias_norm = $norm LIMIT 1";
            cmd.Parameters.AddWithValue("$norm", normalized);
            return cmd.ExecuteScalar() is long aliasId ? (int)aliasId : null;
        }
        catch { return null; }
    }

    public int Count()
    {
        try
        {
            using var db = Open();
            var cmd = db.CreateCommand();
            cmd.CommandText = "SELECT COUNT(*) FROM bible_dictionary";
            return Convert.ToInt32(cmd.ExecuteScalar() ?? 0);
        }
        catch { return 0; }
    }

    /// <summary>Versets où la fiche apparaît, dans l'ordre canonique.</summary>
    public List<DictionaryOccurrence> GetOccurrences(int dictId, int limit = 500)
    {
        var result = new List<DictionaryOccurrence>();
        try
        {
            using var db = Open();
            var cmd = db.CreateCommand();
            cmd.CommandText = """
                SELECT l.book_number, COALESCE(b.mg, ''), l.chapter, l.verse
                FROM dictionary_links l
                LEFT JOIN bible_books b ON b.numero = l.book_number
                WHERE l.dict_id = $id
                GROUP BY l.book_number, l.chapter, l.verse
                ORDER BY l.book_number, l.chapter, l.verse
                LIMIT $limit
                """;
            cmd.Parameters.AddWithValue("$id", dictId);
            cmd.Parameters.AddWithValue("$limit", limit);

            using var reader = cmd.ExecuteReader();
            while (reader.Read())
            {
                result.Add(new DictionaryOccurrence
                {
                    BookNumber = reader.GetInt32(0),
                    Book = reader.IsDBNull(1) ? "" : reader.GetString(1),
                    Chapter = reader.GetInt32(2),
                    Verse = reader.GetInt32(3)
                });
            }
        }
        catch { }
        return result;
    }

    public int CountOccurrences(int dictId)
    {
        try
        {
            using var db = Open();
            var cmd = db.CreateCommand();
            cmd.CommandText = """
                SELECT COUNT(*) FROM (
                    SELECT 1 FROM dictionary_links
                    WHERE dict_id = $id
                    GROUP BY book_number, chapter, verse)
                """;
            cmd.Parameters.AddWithValue("$id", dictId);
            return Convert.ToInt32(cmd.ExecuteScalar() ?? 0);
        }
        catch { return 0; }
    }

    /// <summary>Mot du jour, stable pour la date (décalable).</summary>
    public DictionaryEntry? GetDailyWord(int offset = 0)
    {
        var total = Count();
        if (total <= 0) return null;

        var today = DateTime.Today;
        var day = today.Year * 1000L + today.DayOfYear;
        var seed = day * 31L + offset * 7919L;
        var index = Math.Abs(new Random((int)(seed & 0x7fffffff)).Next()) % total;

        try
        {
            using var db = Open();
            var cmd = db.CreateCommand();
            cmd.CommandText = SelectEntry + "ORDER BY id LIMIT 1 OFFSET $offset";
            cmd.Parameters.AddWithValue("$offset", index);
            using var reader = cmd.ExecuteReader();
            return reader.Read() ? ReadEntry(reader) : null;
        }
        catch { return null; }
    }

    // =========================================================
    // OUTILS
    // =========================================================

    private static List<DictionaryEntry> ReadEntries(SqliteCommand cmd)
    {
        var entries = new List<DictionaryEntry>();
        using var reader = cmd.ExecuteReader();
        while (reader.Read()) entries.Add(ReadEntry(reader));
        return entries;
    }

    private static DictionaryEntry ReadEntry(SqliteDataReader reader) => new()
    {
        Id = reader.GetInt32(0),
        Headword = reader.IsDBNull(1) ? "" : reader.GetString(1),
        HeadwordNorm = reader.IsDBNull(2) ? "" : reader.GetString(2),
        Qualifier = reader.IsDBNull(3) ? null : reader.GetString(3),
        Definition = reader.IsDBNull(4) ? "" : reader.GetString(4)
    };

    public static string Normalize(string? value) =>
        value is null
            ? ""
            : value.Trim().ToLowerInvariant()
                .Replace('’', '\'')
                .Replace("  ", " ")
                .Replace("\t", " ");

    private static string EscapeLike(string value) =>
        value.Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_");
}
