using System.Text.Json;
using BaibolyDesktop.Models;
using Microsoft.Data.Sqlite;

namespace BaibolyDesktop.Data;

/// <summary>
/// Portage de com.fa.baiboly.data.AinaMofonainaRepository / DbHelper.
/// Le livret est lu dans data/mofonaina.json (même fichier que le mobile),
/// puis rangé dans aina_mofonaina.db — même table, même déduplication par id.
/// </summary>
public class AinaRepository
{
    private readonly string _path;
    private readonly string? _jsonPath;
    private bool _synced;

    public AinaRepository(string? dbPath = null, string? jsonPath = null)
    {
        _path = dbPath ?? Path.Combine(
            Path.GetDirectoryName(BibleDatabase.DefaultPath) ?? ".",
            "aina_mofonaina.db");
        _jsonPath = jsonPath ?? DefaultJsonPath;

        var directory = Path.GetDirectoryName(_path);
        if (!string.IsNullOrEmpty(directory)) Directory.CreateDirectory(directory);

        EnsureSchema();
    }

    /// <summary>Chemin du livret JSON : data/mofonaina.json près de l'exe,
    /// sinon data/ du dépôt (mode dotnet run).</summary>
    public static string? DefaultJsonPath
    {
        get
        {
            var baseDir = AppContext.BaseDirectory;
            var candidates = new[]
            {
                Path.Combine(baseDir, "data", "mofonaina.json"),
                Path.GetFullPath(Path.Combine(baseDir, "..", "..", "..", "..", "data", "mofonaina.json")),
                Path.GetFullPath(Path.Combine(baseDir, "..", "..", "..", "data", "mofonaina.json"))
            };
            return candidates.FirstOrDefault(File.Exists);
        }
    }

    private SqliteConnection Open()
    {
        var connection = new SqliteConnection($"Data Source={_path}");
        connection.Open();
        return connection;
    }

    private void EnsureSchema()
    {
        using var db = Open();
        var cmd = db.CreateCommand();
        cmd.CommandText = """
            CREATE TABLE IF NOT EXISTS aina_mofonaina_days (
                id TEXT PRIMARY KEY,
                date_iso TEXT,
                day_index INTEGER,
                day_name_mg TEXT,
                day_name_en TEXT,
                month_mg TEXT,
                month_fr TEXT,
                year INTEGER,
                bible_reference TEXT,
                theme_slogan TEXT,
                meditation TEXT,
                message_today TEXT,
                prayer TEXT
            );
            CREATE INDEX IF NOT EXISTS idx_aina_date ON aina_mofonaina_days(date_iso);
            """;
        cmd.ExecuteNonQuery();
    }

    // =========================================================
    // SYNCHRONISATION JSON -> SQLITE
    // =========================================================

    /// <summary>Insère les jours absents (déduplication par id).</summary>
    public int SyncFromJson()
    {
        if (string.IsNullOrEmpty(_jsonPath) || !File.Exists(_jsonPath)) return 0;

        try
        {
            var root = JsonDocument.Parse(File.ReadAllText(_jsonPath)).RootElement;
            if (!root.TryGetProperty("days", out var days) ||
                days.ValueKind != JsonValueKind.Array) return 0;

            using var db = Open();
            using var transaction = db.BeginTransaction();
            var inserted = 0;

            foreach (var day in days.EnumerateArray())
            {
                var cmd = db.CreateCommand();
                cmd.Transaction = transaction;
                cmd.CommandText = """
                    INSERT OR IGNORE INTO aina_mofonaina_days
                        (id, date_iso, day_index, day_name_mg, day_name_en, month_mg,
                         month_fr, year, bible_reference, theme_slogan, meditation,
                         message_today, prayer)
                    VALUES
                        ($id, $date, $index, $dayName, $dayEn, $month, $monthFr,
                         $year, $reference, $theme, $meditation, $message, $prayer)
                    """;
                cmd.Parameters.AddWithValue("$id", Str(day, "id"));
                cmd.Parameters.AddWithValue("$date", Str(day, "date_iso"));
                cmd.Parameters.AddWithValue("$index", Int(day, "day_index"));
                cmd.Parameters.AddWithValue("$dayName", Str(day, "day_name_mg"));
                cmd.Parameters.AddWithValue("$dayEn", Str(day, "day_name_en"));
                cmd.Parameters.AddWithValue("$month", Str(day, "month_mg"));
                cmd.Parameters.AddWithValue("$monthFr", Str(day, "month_fr"));
                cmd.Parameters.AddWithValue("$year", Int(day, "year"));
                cmd.Parameters.AddWithValue("$reference", Str(day, "bible_reference"));
                cmd.Parameters.AddWithValue("$theme", Str(day, "theme_slogan"));
                cmd.Parameters.AddWithValue("$meditation", Str(day, "meditation"));
                cmd.Parameters.AddWithValue("$message", Str(day, "message_today"));
                cmd.Parameters.AddWithValue("$prayer", Str(day, "prayer"));
                inserted += cmd.ExecuteNonQuery();
            }

            transaction.Commit();
            _synced = true;
            return inserted;
        }
        catch
        {
            return 0;
        }
    }

    private static string Str(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) ? value.ToString() : "";

    private static int Int(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) && value.TryGetInt32(out var number)
            ? number : 0;

    /// <summary>Auteur du livret (section cover du JSON).</summary>
    public string Author
    {
        get
        {
            if (string.IsNullOrEmpty(_jsonPath) || !File.Exists(_jsonPath)) return "";
            try
            {
                var root = JsonDocument.Parse(File.ReadAllText(_jsonPath)).RootElement;
                return root.TryGetProperty("cover", out var cover)
                       && cover.TryGetProperty("author", out var author)
                    ? author.ToString()
                    : "";
            }
            catch { return ""; }
        }
    }

    // =========================================================
    // LECTURE
    // =========================================================

    private void EnsureSynced()
    {
        if (_synced) return;
        _synced = true;
        if (Count() == 0) SyncFromJson();
    }

    public int Count()
    {
        try
        {
            using var db = Open();
            var cmd = db.CreateCommand();
            cmd.CommandText = "SELECT COUNT(*) FROM aina_mofonaina_days";
            return Convert.ToInt32(cmd.ExecuteScalar() ?? 0);
        }
        catch { return 0; }
    }

    public AinaDay? GetToday()
    {
        EnsureSynced();
        var today = DateTime.Today.ToString("yyyy-MM-dd");
        return GetByDate(today) ?? GetMostRecent();
    }

    public AinaDay? GetByDate(string dateIso)
    {
        EnsureSynced();
        return QueryOne("WHERE date_iso = $value", dateIso);
    }

    public AinaDay? GetMostRecent()
    {
        EnsureSynced();
        return QueryOne("ORDER BY date_iso DESC LIMIT 1", null);
    }

    private AinaDay? QueryOne(string clause, string? value)
    {
        try
        {
            using var db = Open();
            var cmd = db.CreateCommand();
            cmd.CommandText = "SELECT * FROM aina_mofonaina_days " + clause;
            if (value is not null) cmd.Parameters.AddWithValue("$value", value);
            using var reader = cmd.ExecuteReader();
            return reader.Read() ? Read(reader, Author) : null;
        }
        catch { return null; }
    }

    public List<AinaDay> GetMonth(int year, int month)
    {
        EnsureSynced();
        var result = new List<AinaDay>();
        try
        {
            using var db = Open();
            var cmd = db.CreateCommand();
            cmd.CommandText = """
                SELECT * FROM aina_mofonaina_days
                WHERE date_iso LIKE $pattern
                ORDER BY day_index ASC
                """;
            cmd.Parameters.AddWithValue("$pattern", $"{year}-{month:00}-%");
            using var reader = cmd.ExecuteReader();
            var author = Author;
            while (reader.Read()) result.Add(Read(reader, author));
        }
        catch { }
        return result;
    }

    private static AinaDay Read(SqliteDataReader reader, string author)
    {
        string Get(string column)
        {
            var ordinal = reader.GetOrdinal(column);
            return reader.IsDBNull(ordinal) ? "" : reader.GetString(ordinal);
        }
        int GetInt(string column)
        {
            var ordinal = reader.GetOrdinal(column);
            return reader.IsDBNull(ordinal) ? 0 : reader.GetInt32(ordinal);
        }

        return new AinaDay
        {
            Id = Get("id"),
            DateIso = Get("date_iso"),
            DayIndex = GetInt("day_index"),
            DayNameMg = Get("day_name_mg"),
            MonthMg = Get("month_mg"),
            Year = GetInt("year"),
            BibleReference = Get("bible_reference"),
            ThemeSlogan = Get("theme_slogan"),
            Meditation = Get("meditation"),
            MessageToday = Get("message_today"),
            Prayer = Get("prayer"),
            Author = author
        };
    }

    /// <summary>Mois disponibles (année, mois, libellé malgache).</summary>
    public List<(int Year, int Month, string Label)> GetMonths()
    {
        EnsureSynced();
        var result = new List<(int, int, string)>();
        try
        {
            using var db = Open();
            var cmd = db.CreateCommand();
            cmd.CommandText = """
                SELECT year, CAST(substr(date_iso, 6, 2) AS INTEGER) AS month,
                       MAX(month_mg)
                FROM aina_mofonaina_days
                GROUP BY year, month
                ORDER BY year DESC, month DESC
                """;
            using var reader = cmd.ExecuteReader();
            while (reader.Read())
                result.Add((reader.GetInt32(0), reader.GetInt32(1),
                    reader.IsDBNull(2) ? "" : reader.GetString(2)));
        }
        catch { }
        return result;
    }
}
