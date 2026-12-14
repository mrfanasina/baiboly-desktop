using BaibolyDesktop.Models;
using Microsoft.Data.Sqlite;

namespace BaibolyDesktop.Data;

/// <summary>
/// Portage de com.fa.baiboly.data.playback.PlaybackStore. Base séparée
/// playbacks.db (même schéma), fichiers audio rangés dans data/playbacks.
/// </summary>
public class PlaybackRepository
{
    private readonly string _path;
    public string Folder { get; }

    public PlaybackRepository(string? dbPath = null, string? folder = null)
    {
        var dataDir = Path.GetDirectoryName(BibleDatabase.DefaultPath) ?? ".";
        _path = dbPath ?? Path.Combine(dataDir, "playbacks.db");
        Folder = folder ?? Path.Combine(dataDir, "playbacks");

        Directory.CreateDirectory(dataDir);
        Directory.CreateDirectory(Folder);
        EnsureSchema();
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
            CREATE TABLE IF NOT EXISTS playbacks (
                id INTEGER PRIMARY KEY AUTOINCREMENT,
                category TEXT NOT NULL,
                number INTEGER NOT NULL,
                title TEXT,
                file_path TEXT NOT NULL,
                source TEXT,
                created_at INTEGER,
                label TEXT,
                doc_uri TEXT
            );
            CREATE INDEX IF NOT EXISTS idx_playback_song ON playbacks(category, number);
            """;
        cmd.ExecuteNonQuery();
    }

    public List<Playback> GetAll(string category, int number)
    {
        var cat = (category ?? "").Trim().ToLowerInvariant();
        if (cat.Length == 0) return new List<Playback>();

        try
        {
            using var db = Open();
            var cmd = db.CreateCommand();
            cmd.CommandText = """
                SELECT id, category, number, title, file_path, source, created_at, label, doc_uri
                FROM playbacks
                WHERE category = $category AND number = $number
                ORDER BY created_at DESC, id DESC
                """;
            cmd.Parameters.AddWithValue("$category", cat);
            cmd.Parameters.AddWithValue("$number", number);
            return Read(cmd);
        }
        catch { return new List<Playback>(); }
    }

    public Playback? Get(string category, int number) =>
        GetAll(category, number).FirstOrDefault();

    public List<Playback> GetAllPlaybacks()
    {
        try
        {
            using var db = Open();
            var cmd = db.CreateCommand();
            cmd.CommandText = """
                SELECT id, category, number, title, file_path, source, created_at, label, doc_uri
                FROM playbacks
                ORDER BY category ASC, number ASC, created_at DESC
                """;
            return Read(cmd);
        }
        catch { return new List<Playback>(); }
    }

    private static List<Playback> Read(SqliteCommand cmd)
    {
        var list = new List<Playback>();
        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            list.Add(new Playback
            {
                Id = reader.GetInt64(0),
                Category = reader.IsDBNull(1) ? "" : reader.GetString(1),
                Number = reader.IsDBNull(2) ? 0 : reader.GetInt32(2),
                Title = reader.IsDBNull(3) ? "" : reader.GetString(3),
                FilePath = reader.IsDBNull(4) ? "" : reader.GetString(4),
                Source = reader.IsDBNull(5) ? Playback.SourceLocal : reader.GetString(5),
                CreatedAt = reader.IsDBNull(6) ? 0 : reader.GetInt64(6),
                Label = reader.IsDBNull(7) ? null : reader.GetString(7),
                DocUri = reader.IsDBNull(8) ? null : reader.GetString(8)
            });
        }
        return list;
    }

    public long Add(string category, int number, string title, string filePath,
                    string source, string? label = null)
    {
        using var db = Open();
        var cmd = db.CreateCommand();
        cmd.CommandText = """
            INSERT INTO playbacks
                (category, number, title, file_path, source, created_at, label, doc_uri)
            VALUES
                ($category, $number, $title, $path, $source, $created, $label, NULL);
            SELECT last_insert_rowid();
            """;
        cmd.Parameters.AddWithValue("$category", category.Trim().ToLowerInvariant());
        cmd.Parameters.AddWithValue("$number", number);
        cmd.Parameters.AddWithValue("$title", title ?? "");
        cmd.Parameters.AddWithValue("$path", filePath);
        cmd.Parameters.AddWithValue("$source", source);
        cmd.Parameters.AddWithValue("$created", DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());
        cmd.Parameters.AddWithValue("$label", (object?)label ?? DBNull.Value);
        return Convert.ToInt64(cmd.ExecuteScalar() ?? 0L);
    }

    public void Remove(long id)
    {
        using var db = Open();
        var cmd = db.CreateCommand();
        cmd.CommandText = "DELETE FROM playbacks WHERE id = $id";
        cmd.Parameters.AddWithValue("$id", id);
        cmd.ExecuteNonQuery();
    }

    /// <summary>Copie un fichier choisi dans le dossier de l'app.</summary>
    public string ImportFile(string sourcePath, string category, int number)
    {
        var extension = Path.GetExtension(sourcePath);
        if (string.IsNullOrWhiteSpace(extension)) extension = ".mp3";
        var target = Path.Combine(Folder,
            $"{category.ToLowerInvariant()}_{number:000}_{DateTime.Now:HHmmss}{extension}");
        File.Copy(sourcePath, target, overwrite: true);
        return target;
    }

    /// <summary>Télécharge le MP3 serveur dans le cache local.</summary>
    public async Task<string> DownloadAsync(Playback playback, CancellationToken cancellation = default)
    {
        if (File.Exists(playback.FilePath)) return playback.FilePath;

        var url = Playback.BuildUrl(playback.Category, playback.Number);
        var target = Path.Combine(Folder,
            $"{playback.Category}_{playback.Number:000}.mp3");

        using var http = new HttpClient { Timeout = TimeSpan.FromMinutes(3) };
        using var response = await http.GetAsync(url, cancellation);
        response.EnsureSuccessStatusCode();

        await using var stream = await response.Content.ReadAsStreamAsync(cancellation);
        await using var file = File.Create(target);
        await stream.CopyToAsync(file, cancellation);
        return target;
    }
}
