using System.Text;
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

    /// <summary>Nom de catégorie tel qu'écrit dans la base : FIF est l'ancien
    /// nom de SAFIF, et HIRA celui de FFPM.</summary>
    public static string NormalizeCategory(string? category)
    {
        var value = (category ?? "").Trim().ToUpperInvariant();
        return value switch
        {
            "FIF" => "SAFIF",
            "HIRA" => "FFPM",
            _ => value
        };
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
            cmd.Parameters.AddWithValue("$category",
                NormalizeCategory(category).ToLowerInvariant());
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
            cmd.Parameters.AddWithValue("$category",
                NormalizeCategory(category).ToLowerInvariant());
            cmd.Parameters.AddWithValue("$q", "%" + query.Trim() + "%");
            return ReadSongs(cmd);
        }
        catch
        {
            return new List<Song>();
        }
    }

    /// <summary>Recherche dans tous les hira, toutes catégories (recherche globale).</summary>
    public List<Song> SearchAllSongs(string query, int limit = 30)
    {
        try
        {
            using var db = Open();
            var cmd = db.CreateCommand();
            cmd.CommandText = SongSelect + "\n" + """
                WHERE s.lohateny LIKE $q
                   OR EXISTS (
                        SELECT 1 FROM verses v
                        WHERE v.song_id = s.id AND v.tononkira LIKE $q
                      )
                ORDER BY s.sokajy, s.laharana
                LIMIT $limit
                """;
            cmd.Parameters.AddWithValue("$q", "%" + query.Trim() + "%");
            cmd.Parameters.AddWithValue("$limit", limit);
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

    // =========================
    // SOLFA (tables ajoutées à baiboly_mg.db)
    // =========================

    /// <summary>Vrai si le hira possède une partition solfa importée.</summary>
    public bool HasSolfa(string songId)
    {
        try
        {
            using var db = Open();
            var cmd = db.CreateCommand();
            cmd.CommandText = "SELECT 1 FROM song_solfa_meta WHERE song_id = $songId LIMIT 1";
            cmd.Parameters.AddWithValue("$songId", songId);
            return cmd.ExecuteScalar() is not null;
        }
        catch
        {
            // Base plus ancienne sans les tables solfa : le bouton reste caché.
            return false;
        }
    }

    /// <summary>
    /// Partition solfa d'un hira, lignes regroupées dans l'ordre d'impression.
    /// Retourne null si le chant n'en a pas (ou si la table n'existe pas).
    /// </summary>
    public SolfaSheet? GetSolfa(string songId)
    {
        try
        {
            using var db = Open();

            var meta = db.CreateCommand();
            meta.CommandText = """
                SELECT key_sig, time_sig, tempo, pages, note_count
                FROM song_solfa_meta
                WHERE song_id = $songId
                """;
            meta.Parameters.AddWithValue("$songId", songId);

            SolfaSheet sheet;
            using (var reader = meta.ExecuteReader())
            {
                if (!reader.Read()) return null;
                sheet = new SolfaSheet
                {
                    SongId = songId,
                    KeySig = reader.IsDBNull(0) ? null : reader.GetString(0),
                    TimeSig = reader.IsDBNull(1) ? null : reader.GetString(1),
                    Tempo = reader.IsDBNull(2) ? null : reader.GetString(2),
                    Pages = reader.IsDBNull(3) ? 0 : reader.GetInt32(3),
                    NoteCount = reader.IsDBNull(4) ? 0 : reader.GetInt32(4)
                };
            }

            var cmd = db.CreateCommand();
            cmd.CommandText = """
                SELECT page, line_no, seq, kind, content
                FROM song_solfa
                WHERE song_id = $songId
                ORDER BY page, line_no, seq
                """;
            cmd.Parameters.AddWithValue("$songId", songId);

            var page = -1;
            var line = -1;
            var number = 0;
            var text = new StringBuilder();
            var notation = 0;
            var lyrics = 0;

            using var rows = cmd.ExecuteReader();
            while (rows.Read())
            {
                var nextPage = rows.GetInt32(0);
                var nextLine = rows.GetInt32(1);
                var kind = rows.IsDBNull(3) ? "mixed" : rows.GetString(3);
                var content = rows.IsDBNull(4) ? "" : rows.GetString(4);

                if (nextPage != page)
                {
                    Flush();
                    page = nextPage;
                    line = -1;
                    number = 0;
                }
                if (nextLine != line)
                {
                    Flush();
                    line = nextLine;
                    number++;
                }

                if (text.Length > 0) text.Append(' ');
                text.Append(content);
                if (kind == "solfa") notation++;
                else if (kind == "lyric") lyrics++;
            }
            Flush();

            return sheet;

            void Flush()
            {
                if (text.Length == 0) return;
                var total = notation + lyrics;
                sheet.Lines.Add(new SolfaLine
                {
                    Page = page,
                    Number = number,
                    // Une ligne de notation contient aussi des marques (|, -, .)
                    // et parfois une syllabe isolée : on se base sur la
                    // dominante (70 %), sinon la ligne est "mixed".
                    Kind = total == 0 ? "mark"
                         : notation * 10 >= total * 7 ? "solfa"
                         : lyrics * 10 >= total * 7 ? "lyric"
                         : "mixed",
                    Text = text.ToString()
                });
                text.Clear();
                notation = 0;
                lyrics = 0;
            }
        }
        catch
        {
            return null;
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

    /// <summary>Fanekena dont le code ou le texte contient la recherche.</summary>
    public List<Creed> SearchCreeds(string query, int limit = 10)
    {
        try
        {
            using var db = Open();
            var cmd = db.CreateCommand();
            cmd.CommandText = """
                SELECT id, code, text
                FROM creeds
                WHERE language = 'mg'
                  AND (code LIKE $q OR text LIKE $q)
                ORDER BY id
                LIMIT $limit
                """;
            cmd.Parameters.AddWithValue("$q", "%" + query.Trim() + "%");
            cmd.Parameters.AddWithValue("$limit", limit);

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
