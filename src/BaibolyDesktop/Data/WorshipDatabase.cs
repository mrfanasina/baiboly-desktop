using BaibolyDesktop.Models;
using Microsoft.Data.Sqlite;

namespace BaibolyDesktop.Data;

/// <summary>
/// Fihirana (songs / verses / authors) et Fanekena (creeds), lus dans le
/// MÊME fichier SQLite que le mobile (baiboly_mg.db). Les requêtes sont
/// celles de FihiranaRepository et FanekenaRepository côté Java, sans FTS5
/// (le module n'est pas garanti dans le SQLite livré avec .NET) : la
/// recherche retombe sur LIKE, comme le fallback mobile.
/// </summary>
public class WorshipDatabase
{
    private readonly string _dbPath;

    public WorshipDatabase(string? dbPath = null) => _dbPath = dbPath ?? BibleDatabase.DefaultPath;

    public bool Exists => File.Exists(_dbPath);

    private SqliteConnection Open()
    {
        var connection = new SqliteConnection($"Data Source={_dbPath}");
        connection.Open();
        return connection;
    }

    // =========================
    // FIHIRANA
    // =========================

    /// <summary>Catégories de chants ("FFPM", "FF", "SAFIF"…), comme getCategories().</summary>
    public List<string> GetSongCategories()
    {
        try
        {
            using var db = Open();
            var cmd = db.CreateCommand();
            cmd.CommandText = """
                SELECT DISTINCT sokajy FROM songs
                WHERE sokajy IS NOT NULL AND trim(sokajy) <> ''
                ORDER BY sokajy
                """;

            var categories = new List<string>();
            using var reader = cmd.ExecuteReader();
            while (reader.Read())
                categories.Add(reader.GetString(0).Trim().ToUpperInvariant());
            return categories;
        }
        catch
        {
            return new List<string>();
        }
    }

    /// <summary>Tous les hira d'une catégorie, triés par numéro.</summary>
    public List<Song> GetSongs(string category)
    {
        try
        {
            using var db = Open();
            var cmd = db.CreateCommand();
            cmd.CommandText = SongSelect + "\n" + """
                WHERE s.sokajy = $category
                ORDER BY s.laharana
                """;
            cmd.Parameters.AddWithValue("$category", category.Trim().ToLowerInvariant());
            return ReadSongs(cmd);
        }
        catch
        {
            return new List<Song>();
        }
    }

    /// <summary>Recherche dans le titre ET les paroles (fallback LIKE mobile).</summary>
    public List<Song> SearchSongs(string query, string category)
    {
        try
        {
            using var db = Open();
            var cmd = db.CreateCommand();
            cmd.CommandText = SongSelect + "\n" + """
                WHERE s.sokajy = $category
                  AND (
                        s.lohateny LIKE $q
                     OR EXISTS (
                          SELECT 1 FROM verses v
                          WHERE v.song_id = s.id AND v.tononkira LIKE $q
                        )
                      )
                ORDER BY s.laharana
                LIMIT 100
                """;
            cmd.Parameters.AddWithValue("$category", category.Trim().ToLowerInvariant());
            cmd.Parameters.AddWithValue("$q", "%" + query.Trim() + "%");
            return ReadSongs(cmd);
        }
        catch
        {
            return new List<Song>();
        }
    }

    /// <summary>Couplets d'un hira, refrain inclus (andininy = 0).</summary>
    public List<SongVerse> GetSongVerses(string songId)
    {
        try
        {
            using var db = Open();
            var cmd = db.CreateCommand();
            cmd.CommandText = """
                SELECT song_id, andininy, tononkira, fiverenany
                FROM verses
                WHERE song_id = $songId
                ORDER BY andininy, id
                """;
            cmd.Parameters.AddWithValue("$songId", songId);

            var verses = new List<SongVerse>();
            using var reader = cmd.ExecuteReader();
            while (reader.Read())
            {
                verses.Add(new SongVerse
                {
                    SongId = reader.IsDBNull(0) ? songId : reader.GetString(0),
                    Number = reader.IsDBNull(1) ? 0 : reader.GetInt32(1),
                    Text = reader.IsDBNull(2) ? "" : reader.GetString(2),
                    IsRefrain = !reader.IsDBNull(3) && Convert.ToInt64(reader.GetValue(3)) != 0
                });
            }
            return verses;
        }
        catch
        {
            return new List<SongVerse>();
        }
    }

    /// <summary>Auteurs du hira (jointure song_authors, comme getAuthors()).</summary>
    public List<string> GetSongAuthors(string songId)
    {
        try
        {
            using var db = Open();
            var cmd = db.CreateCommand();
            cmd.CommandText = """
                SELECT a.name
                FROM authors a
                JOIN song_authors sa ON a.id = sa.author_id
                WHERE sa.song_id = $songId
                """;
            cmd.Parameters.AddWithValue("$songId", songId);

            var authors = new List<string>();
            using var reader = cmd.ExecuteReader();
            while (reader.Read())
                if (!reader.IsDBNull(0)) authors.Add(reader.GetString(0));
            return authors;
        }
        catch
        {
            return new List<string>();
        }
    }

    private const string SongSelect = """
        SELECT s.id, s.laharana, s.sokajy, s.lohateny,
               (SELECT v.tononkira FROM verses v
                WHERE v.song_id = s.id
                  AND v.tononkira IS NOT NULL
                  AND trim(v.tononkira) <> ''
                ORDER BY v.andininy LIMIT 1)
        FROM songs s
        """;

    private static List<Song> ReadSongs(SqliteCommand cmd)
    {
        var songs = new List<Song>();
        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            songs.Add(new Song
            {
                Id = reader.IsDBNull(0) ? "" : reader.GetString(0),
                Number = reader.IsDBNull(1) ? 0 : reader.GetInt32(1),
                Category = reader.IsDBNull(2) ? "" : reader.GetString(2),
                Title = reader.IsDBNull(3) ? "" : reader.GetString(3),
                FirstVerse = Preview(reader.IsDBNull(4) ? null : reader.GetString(4))
            });
        }
        return songs;
    }

    private static string Preview(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return "";
        var flat = string.Join(" ", raw.Split(
            new[] { ' ', '\r', '\n', '\t' },
            StringSplitOptions.RemoveEmptyEntries));
        return flat.Length > 80 ? flat[..80].TrimEnd() + "…" : flat;
    }

    // =========================
    // FANEKENA
    // =========================

    /// <summary>Un fanekena par code, en malgache (comme getAllWithText()).</summary>
    public List<Creed> GetCreeds()
    {
        try
        {
            using var db = Open();
            var cmd = db.CreateCommand();
            cmd.CommandText = """
                SELECT id, code, text
                FROM creeds
                WHERE language = 'mg' AND code IS NOT NULL
                ORDER BY id
                """;

            var creeds = new List<Creed>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            using var reader = cmd.ExecuteReader();
            while (reader.Read())
            {
                var code = reader.IsDBNull(1) ? "" : reader.GetString(1);
                if (!seen.Add(code)) continue;
                creeds.Add(new Creed
                {
                    Id = reader.GetInt32(0),
                    Code = code,
                    Text = reader.IsDBNull(2) ? "" : reader.GetString(2)
                });
            }
            return creeds;
        }
        catch
        {
            return new List<Creed>();
        }
    }
}
