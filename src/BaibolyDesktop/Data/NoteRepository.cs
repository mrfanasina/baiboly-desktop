using BaibolyDesktop.Models;
using Microsoft.Data.Sqlite;

namespace BaibolyDesktop.Data;

/// <summary>
/// Portage de com.fa.baiboly.data.notes.NoteDbHelper + NoteRepository.
/// Même fichier (baiboly_notes.db), mêmes colonnes et même ordre
/// (épinglées d'abord, puis la plus récemment modifiée) que le mobile.
/// </summary>
public class NoteRepository
{
    private readonly string _path;

    public NoteRepository(string? dbPath = null)
    {
        _path = dbPath ?? Path.Combine(
            Path.GetDirectoryName(BibleDatabase.DefaultPath) ?? ".",
            "baiboly_notes.db");

        var directory = Path.GetDirectoryName(_path);
        if (!string.IsNullOrEmpty(directory)) Directory.CreateDirectory(directory);

        EnsureSchema();
    }

    public string DatabasePath => _path;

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
            CREATE TABLE IF NOT EXISTS notes (
                id INTEGER PRIMARY KEY AUTOINCREMENT,
                source_type TEXT NOT NULL,
                ref_label TEXT NOT NULL DEFAULT '',
                ref_key TEXT NOT NULL DEFAULT '',
                body_json TEXT NOT NULL DEFAULT '',
                plain_text TEXT NOT NULL DEFAULT '',
                color TEXT,
                pinned INTEGER NOT NULL DEFAULT 0,
                created_at INTEGER NOT NULL,
                updated_at INTEGER NOT NULL
            );
            CREATE INDEX IF NOT EXISTS idx_notes_ref ON notes (source_type, ref_key);
            CREATE INDEX IF NOT EXISTS idx_notes_updated ON notes (updated_at DESC);
            """;
        cmd.ExecuteNonQuery();
    }

    // =========================================================
    // LIRE
    // =========================================================

    /// <summary>Notes filtrées par texte (corps ou référence) et par source.</summary>
    public List<Note> GetAll(string? search = null, string? sourceType = null)
    {
        using var db = Open();
        var cmd = db.CreateCommand();

        var where = new List<string>();
        if (!string.IsNullOrWhiteSpace(search))
        {
            where.Add("(plain_text LIKE $q OR ref_label LIKE $q)");
            cmd.Parameters.AddWithValue("$q", "%" + search.Trim() + "%");
        }
        if (!string.IsNullOrWhiteSpace(sourceType) && sourceType != "all")
        {
            where.Add("source_type = $source");
            cmd.Parameters.AddWithValue("$source", sourceType);
        }

        cmd.CommandText = "SELECT * FROM notes"
            + (where.Count > 0 ? " WHERE " + string.Join(" AND ", where) : "")
            + " ORDER BY pinned DESC, updated_at DESC";

        var notes = new List<Note>();
        using var reader = cmd.ExecuteReader();
        while (reader.Read()) notes.Add(Read(reader));
        return notes;
    }

    public Note? GetById(long id)
    {
        using var db = Open();
        var cmd = db.CreateCommand();
        cmd.CommandText = "SELECT * FROM notes WHERE id = $id";
        cmd.Parameters.AddWithValue("$id", id);

        using var reader = cmd.ExecuteReader();
        return reader.Read() ? Read(reader) : null;
    }

    public int CountForSource(string sourceType, string refKey)
    {
        if (string.IsNullOrEmpty(refKey)) return 0;

        using var db = Open();
        var cmd = db.CreateCommand();
        cmd.CommandText = "SELECT COUNT(*) FROM notes WHERE source_type = $source AND ref_key = $key";
        cmd.Parameters.AddWithValue("$source", sourceType);
        cmd.Parameters.AddWithValue("$key", refKey);
        return Convert.ToInt32(cmd.ExecuteScalar() ?? 0);
    }

    // =========================================================
    // ÉCRIRE
    // =========================================================

    /// <summary>Insère (id ≤ 0) ou met à jour, et retourne l'identifiant.</summary>
    public long Save(Note note)
    {
        return note.Id <= 0 ? Insert(note) : Update(note);
    }

    public long Insert(Note note)
    {
        var now = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        note.CreatedAt = now;
        note.UpdatedAt = now;

        using var db = Open();
        var cmd = db.CreateCommand();
        cmd.CommandText = """
            INSERT INTO notes (source_type, ref_label, ref_key, body_json, plain_text,
                               color, pinned, created_at, updated_at)
            VALUES ($source, $label, $key, $body, $plain, $color, $pinned, $created, $updated);
            SELECT last_insert_rowid();
            """;
        Bind(cmd, note);
        cmd.Parameters.AddWithValue("$created", note.CreatedAt);
        cmd.Parameters.AddWithValue("$updated", note.UpdatedAt);

        note.Id = Convert.ToInt64(cmd.ExecuteScalar() ?? 0);
        return note.Id;
    }

    public long Update(Note note)
    {
        note.UpdatedAt = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();

        using var db = Open();
        var cmd = db.CreateCommand();
        cmd.CommandText = """
            UPDATE notes SET
                source_type = $source, ref_label = $label, ref_key = $key,
                body_json = $body, plain_text = $plain, color = $color,
                pinned = $pinned, updated_at = $updated
            WHERE id = $id
            """;
        Bind(cmd, note);
        cmd.Parameters.AddWithValue("$updated", note.UpdatedAt);
        cmd.Parameters.AddWithValue("$id", note.Id);
        cmd.ExecuteNonQuery();
        return note.Id;
    }

    private static void Bind(SqliteCommand cmd, Note note)
    {
        cmd.Parameters.AddWithValue("$source",
            string.IsNullOrEmpty(note.SourceType) ? Note.TypeFree : note.SourceType);
        cmd.Parameters.AddWithValue("$label", note.RefLabel ?? "");
        cmd.Parameters.AddWithValue("$key", note.RefKey ?? "");
        cmd.Parameters.AddWithValue("$body", note.BodyJson ?? "");
        cmd.Parameters.AddWithValue("$plain", note.PlainText ?? "");
        cmd.Parameters.AddWithValue("$color", (object?)note.Color ?? DBNull.Value);
        cmd.Parameters.AddWithValue("$pinned", note.Pinned ? 1 : 0);
    }

    public void SetPinned(long id, bool pinned)
    {
        using var db = Open();
        var cmd = db.CreateCommand();
        cmd.CommandText = "UPDATE notes SET pinned = $pinned, updated_at = $updated WHERE id = $id";
        cmd.Parameters.AddWithValue("$pinned", pinned ? 1 : 0);
        cmd.Parameters.AddWithValue("$updated", DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());
        cmd.Parameters.AddWithValue("$id", id);
        cmd.ExecuteNonQuery();
    }

    public void Delete(long id)
    {
        using var db = Open();
        var cmd = db.CreateCommand();
        cmd.CommandText = "DELETE FROM notes WHERE id = $id";
        cmd.Parameters.AddWithValue("$id", id);
        cmd.ExecuteNonQuery();
    }

    // =========================================================
    // MAPPAGE
    // =========================================================

    private static Note Read(SqliteDataReader reader)
    {
        var note = new Note
        {
            Id = reader.GetInt64(reader.GetOrdinal("id")),
            SourceType = Str(reader, "source_type", Note.TypeFree),
            RefLabel = Str(reader, "ref_label"),
            RefKey = Str(reader, "ref_key"),
            BodyJson = Str(reader, "body_json"),
            PlainText = Str(reader, "plain_text"),
            Color = reader.IsDBNull(reader.GetOrdinal("color"))
                ? null : reader.GetString(reader.GetOrdinal("color")),
            Pinned = reader.GetInt64(reader.GetOrdinal("pinned")) != 0,
            CreatedAt = reader.GetInt64(reader.GetOrdinal("created_at")),
            UpdatedAt = reader.GetInt64(reader.GetOrdinal("updated_at"))
        };
        note.RefreshDisplay();
        return note;
    }

    private static string Str(SqliteDataReader reader, string column, string fallback = "")
    {
        var ordinal = reader.GetOrdinal(column);
        return reader.IsDBNull(ordinal) ? fallback : reader.GetString(ordinal);
    }
}
