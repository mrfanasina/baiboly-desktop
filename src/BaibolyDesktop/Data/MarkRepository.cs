using BaibolyDesktop.Models;
using Microsoft.Data.Sqlite;

namespace BaibolyDesktop.Data;

/// <summary>
/// Portage de com.fa.baiboly.data.marks.MarkRepository + MarkDbHelper.
/// Même fichier que le mobile (baiboly_marks.db), mêmes colonnes, même
/// contrainte UNIQUE(book_short, chapter, verse, type) : un surlignage et
/// un favori peuvent coexister sur le même verset.
/// </summary>
public class MarkRepository
{
    public const string Highlight = "highlight";
    public const string Favorite = "favorite";

    private readonly string _path;

    public MarkRepository(string? dbPath = null)
    {
        _path = dbPath ?? Path.Combine(
            Path.GetDirectoryName(BibleDatabase.DefaultPath) ?? ".",
            "baiboly_marks.db");

        // Sur une installation neuve (base pas encore copiée), le dossier
        // data/ peut manquer : on le crée pour ne pas perdre les marques.
        var directory = Path.GetDirectoryName(_path);
        if (!string.IsNullOrEmpty(directory)) Directory.CreateDirectory(directory);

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
            CREATE TABLE IF NOT EXISTS verse_marks (
                id INTEGER PRIMARY KEY AUTOINCREMENT,
                book_short TEXT NOT NULL,
                chapter INTEGER NOT NULL,
                verse INTEGER NOT NULL,
                type TEXT NOT NULL,
                color TEXT,
                created_at INTEGER NOT NULL,
                UNIQUE(book_short, chapter, verse, type) ON CONFLICT REPLACE
            )
            """;
        cmd.ExecuteNonQuery();
    }

    public void SetHighlight(string bookShort, int chapter, int verse, string? color)
    {
        if (string.IsNullOrWhiteSpace(color))
        {
            Remove(bookShort, chapter, verse, Highlight);
            return;
        }
        Upsert(bookShort, chapter, verse, Highlight, color);
    }

    public void ToggleFavorite(string bookShort, int chapter, int verse)
    {
        if (Exists(bookShort, chapter, verse, Favorite))
            Remove(bookShort, chapter, verse, Favorite);
        else
            Upsert(bookShort, chapter, verse, Favorite, null);
    }

    private void Upsert(string bookShort, int chapter, int verse, string type, string? color)
    {
        using var db = Open();
        var cmd = db.CreateCommand();
        cmd.CommandText = """
            INSERT INTO verse_marks (book_short, chapter, verse, type, color, created_at)
            VALUES ($book, $chapter, $verse, $type, $color, $created)
            ON CONFLICT(book_short, chapter, verse, type) DO UPDATE SET
                color = excluded.color,
                created_at = excluded.created_at
            """;
        cmd.Parameters.AddWithValue("$book", bookShort);
        cmd.Parameters.AddWithValue("$chapter", chapter);
        cmd.Parameters.AddWithValue("$verse", verse);
        cmd.Parameters.AddWithValue("$type", type);
        cmd.Parameters.AddWithValue("$color", (object?)color ?? DBNull.Value);
        cmd.Parameters.AddWithValue("$created", DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());
        cmd.ExecuteNonQuery();
    }

    private void Remove(string bookShort, int chapter, int verse, string type)
    {
        using var db = Open();
        var cmd = db.CreateCommand();
        cmd.CommandText = """
            DELETE FROM verse_marks
            WHERE book_short = $book AND chapter = $chapter
              AND verse = $verse AND type = $type
            """;
        cmd.Parameters.AddWithValue("$book", bookShort);
        cmd.Parameters.AddWithValue("$chapter", chapter);
        cmd.Parameters.AddWithValue("$verse", verse);
        cmd.Parameters.AddWithValue("$type", type);
        cmd.ExecuteNonQuery();
    }

    private bool Exists(string bookShort, int chapter, int verse, string type)
    {
        using var db = Open();
        var cmd = db.CreateCommand();
        cmd.CommandText = """
            SELECT 1 FROM verse_marks
            WHERE book_short = $book AND chapter = $chapter
              AND verse = $verse AND type = $type
            LIMIT 1
            """;
        cmd.Parameters.AddWithValue("$book", bookShort);
        cmd.Parameters.AddWithValue("$chapter", chapter);
        cmd.Parameters.AddWithValue("$verse", verse);
        cmd.Parameters.AddWithValue("$type", type);
        return cmd.ExecuteScalar() is not null;
    }

    /// <summary>
    /// verseNumber -> état combiné (surlignage + favori) du chapitre,
    /// comme MarkService.getMarksForChapter côté mobile.
    /// </summary>
    public Dictionary<int, VerseMarkState> GetMarksForChapter(string bookShort, int chapter)
    {
        var marks = new Dictionary<int, VerseMarkState>();
        if (string.IsNullOrEmpty(bookShort)) return marks;

        using var db = Open();
        var cmd = db.CreateCommand();
        cmd.CommandText = """
            SELECT verse, type, color
            FROM verse_marks
            WHERE book_short = $book AND chapter = $chapter
            """;
        cmd.Parameters.AddWithValue("$book", bookShort);
        cmd.Parameters.AddWithValue("$chapter", chapter);

        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            var number = reader.GetInt32(0);
            var type = reader.GetString(1);
            var color = reader.IsDBNull(2) ? null : reader.GetString(2);

            if (!marks.TryGetValue(number, out var state))
            {
                state = new VerseMarkState();
                marks[number] = state;
            }

            if (type == Highlight) state.HighlightColor = color;
            else if (type == Favorite) state.IsFavorite = true;
        }
        return marks;
    }
}
