using BaibolyDesktop.Models;
using Microsoft.Data.Sqlite;

namespace BaibolyDesktop.Data;

/// <summary>
/// Portage de com.fa.baiboly.data.fandaharana.FandaharanaService.
/// Mêmes tables `programs` et `program_items` dans baiboly_mg.db, donc les
/// programmes créés sur PC restent lisibles sur mobile (et inversement).
/// </summary>
public class FandaharanaRepository
{
    private readonly string _path;

    public FandaharanaRepository(string? dbPath = null)
    {
        _path = dbPath ?? BibleDatabase.DefaultPath;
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
            CREATE TABLE IF NOT EXISTS programs (
                id INTEGER PRIMARY KEY AUTOINCREMENT,
                name TEXT NOT NULL,
                created_at INTEGER NOT NULL
            );
            CREATE TABLE IF NOT EXISTS program_items (
                id INTEGER PRIMARY KEY AUTOINCREMENT,
                program_id INTEGER NOT NULL,
                type TEXT NOT NULL,
                reference TEXT NOT NULL,
                title TEXT,
                position INTEGER NOT NULL,
                FOREIGN KEY(program_id) REFERENCES programs(id) ON DELETE CASCADE
            );
            """;
        cmd.ExecuteNonQuery();

        // Migrations douces, comme côté mobile.
        AddColumnIfMissing(db, "program_items", "description", "TEXT");
        AddColumnIfMissing(db, "program_items", "favorite", "INTEGER NOT NULL DEFAULT 0");
    }

    private static void AddColumnIfMissing(SqliteConnection db, string table,
                                           string column, string definition)
    {
        try
        {
            var check = db.CreateCommand();
            check.CommandText = $"PRAGMA table_info({table})";
            var exists = false;
            using (var reader = check.ExecuteReader())
            {
                while (reader.Read())
                {
                    if (string.Equals(reader.GetString(1), column,
                            StringComparison.OrdinalIgnoreCase))
                    {
                        exists = true;
                        break;
                    }
                }
            }
            if (exists) return;

            var alter = db.CreateCommand();
            alter.CommandText = $"ALTER TABLE {table} ADD COLUMN {column} {definition}";
            alter.ExecuteNonQuery();
        }
        catch
        {
            // Table déjà à jour ou PRAGMA indisponible : on ne casse rien.
        }
    }

    // =========================================================
    // PROGRAMMES
    // =========================================================

    public List<WorshipProgram> GetAllPrograms()
    {
        using var db = Open();
        var cmd = db.CreateCommand();
        cmd.CommandText = "SELECT id, name, created_at FROM programs ORDER BY created_at DESC";

        var programs = new List<WorshipProgram>();
        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            programs.Add(new WorshipProgram
            {
                Id = reader.GetInt64(0),
                Name = reader.IsDBNull(1) ? "Fivoriana" : reader.GetString(1),
                CreatedAt = reader.IsDBNull(2) ? 0 : reader.GetInt64(2)
            });
        }

        foreach (var program in programs)
            program.Items = GetItems(program.Id);
        return programs;
    }

    public WorshipProgram? GetProgram(long id)
    {
        var program = GetAllPrograms().FirstOrDefault(p => p.Id == id);
        return program;
    }

    public long CreateProgram(string name)
    {
        using var db = Open();
        var cmd = db.CreateCommand();
        cmd.CommandText = """
            INSERT INTO programs (name, created_at) VALUES ($name, $created);
            SELECT last_insert_rowid();
            """;
        cmd.Parameters.AddWithValue("$name",
            string.IsNullOrWhiteSpace(name) ? "Fivoriana" : name.Trim());
        cmd.Parameters.AddWithValue("$created", DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());
        return Convert.ToInt64(cmd.ExecuteScalar() ?? 0L);
    }

    public void RenameProgram(long id, string name)
    {
        using var db = Open();
        var cmd = db.CreateCommand();
        cmd.CommandText = "UPDATE programs SET name = $name WHERE id = $id";
        cmd.Parameters.AddWithValue("$name",
            string.IsNullOrWhiteSpace(name) ? "Fivoriana" : name.Trim());
        cmd.Parameters.AddWithValue("$id", id);
        cmd.ExecuteNonQuery();
    }

    public void DeleteProgram(long id)
    {
        using var db = Open();
        var cmd = db.CreateCommand();
        cmd.CommandText = """
            DELETE FROM program_items WHERE program_id = $id;
            DELETE FROM programs WHERE id = $id;
            """;
        cmd.Parameters.AddWithValue("$id", id);
        cmd.ExecuteNonQuery();
    }

    /// <summary>Duplique un programme et tous ses items.</summary>
    public long DuplicateProgram(long id, string? newName = null)
    {
        var source = GetProgram(id);
        if (source is null) return 0;

        var copyId = CreateProgram(newName ?? source.Name + " (copie)");
        using var db = Open();
        foreach (var item in source.Items)
        {
            var cmd = db.CreateCommand();
            cmd.CommandText = """
                INSERT INTO program_items
                    (program_id, type, reference, title, description, favorite, position)
                VALUES
                    ($program, $type, $reference, $title, $description, $favorite, $position)
                """;
            cmd.Parameters.AddWithValue("$program", copyId);
            cmd.Parameters.AddWithValue("$type", item.Type);
            cmd.Parameters.AddWithValue("$reference", item.Reference);
            cmd.Parameters.AddWithValue("$title", item.Title);
            cmd.Parameters.AddWithValue("$description", (object?)item.Description ?? DBNull.Value);
            cmd.Parameters.AddWithValue("$favorite", item.Favorite ? 1 : 0);
            cmd.Parameters.AddWithValue("$position", item.Position);
            cmd.ExecuteNonQuery();
        }
        return copyId;
    }

    // =========================================================
    // ITEMS
    // =========================================================

    public List<ProgramItem> GetItems(long programId)
    {
        using var db = Open();
        var cmd = db.CreateCommand();
        cmd.CommandText = """
            SELECT id, program_id, type, reference, title, description, favorite, position
            FROM program_items
            WHERE program_id = $program
            ORDER BY favorite DESC, position ASC
            """;
        cmd.Parameters.AddWithValue("$program", programId);

        var items = new List<ProgramItem>();
        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            items.Add(new ProgramItem
            {
                Id = reader.GetInt64(0),
                ProgramId = reader.GetInt64(1),
                Type = reader.IsDBNull(2) ? "verse" : reader.GetString(2),
                Reference = reader.IsDBNull(3) ? "" : reader.GetString(3),
                Title = reader.IsDBNull(4) ? "" : reader.GetString(4),
                Description = reader.IsDBNull(5) ? null : reader.GetString(5),
                Favorite = !reader.IsDBNull(6) && reader.GetInt64(6) != 0,
                Position = reader.IsDBNull(7) ? 0 : reader.GetInt32(7)
            });
        }
        return items;
    }

    public long AddItem(long programId, string type, string reference, string? title,
                        string? description = null)
    {
        using var db = Open();

        var position = 0;
        var max = db.CreateCommand();
        max.CommandText = "SELECT COALESCE(MAX(position), -1) + 1 FROM program_items WHERE program_id = $program";
        max.Parameters.AddWithValue("$program", programId);
        position = Convert.ToInt32(max.ExecuteScalar() ?? 0);

        var cmd = db.CreateCommand();
        cmd.CommandText = """
            INSERT INTO program_items
                (program_id, type, reference, title, description, favorite, position)
            VALUES
                ($program, $type, $reference, $title, $description, 0, $position);
            SELECT last_insert_rowid();
            """;
        cmd.Parameters.AddWithValue("$program", programId);
        cmd.Parameters.AddWithValue("$type", type);
        cmd.Parameters.AddWithValue("$reference", reference);
        cmd.Parameters.AddWithValue("$title", title ?? "");
        cmd.Parameters.AddWithValue("$description", (object?)description ?? DBNull.Value);
        cmd.Parameters.AddWithValue("$position", position);
        return Convert.ToInt64(cmd.ExecuteScalar() ?? 0L);
    }

    public void UpdateItem(ProgramItem item)
    {
        using var db = Open();
        var cmd = db.CreateCommand();
        cmd.CommandText = """
            UPDATE program_items SET
                title = $title, description = $description,
                favorite = $favorite, type = $type, reference = $reference
            WHERE id = $id
            """;
        cmd.Parameters.AddWithValue("$title", item.Title);
        cmd.Parameters.AddWithValue("$description", (object?)item.Description ?? DBNull.Value);
        cmd.Parameters.AddWithValue("$favorite", item.Favorite ? 1 : 0);
        cmd.Parameters.AddWithValue("$type", item.Type);
        cmd.Parameters.AddWithValue("$reference", item.Reference);
        cmd.Parameters.AddWithValue("$id", item.Id);
        cmd.ExecuteNonQuery();
    }

    public void SetFavorite(long itemId, bool favorite)
    {
        using var db = Open();
        var cmd = db.CreateCommand();
        cmd.CommandText = "UPDATE program_items SET favorite = $favorite WHERE id = $id";
        cmd.Parameters.AddWithValue("$favorite", favorite ? 1 : 0);
        cmd.Parameters.AddWithValue("$id", itemId);
        cmd.ExecuteNonQuery();
    }

    public void RemoveItem(long itemId)
    {
        using var db = Open();
        var cmd = db.CreateCommand();
        cmd.CommandText = "DELETE FROM program_items WHERE id = $id";
        cmd.Parameters.AddWithValue("$id", itemId);
        cmd.ExecuteNonQuery();
    }

    /// <summary>Écrit la position de chaque item, dans l'ordre donné.</summary>
    public void Reorder(long programId, IEnumerable<long> orderedIds)
    {
        using var db = Open();
        var index = 0;
        foreach (var id in orderedIds)
        {
            var cmd = db.CreateCommand();
            cmd.CommandText = """
                UPDATE program_items SET position = $position
                WHERE id = $id AND program_id = $program
                """;
            cmd.Parameters.AddWithValue("$position", index++);
            cmd.Parameters.AddWithValue("$id", id);
            cmd.Parameters.AddWithValue("$program", programId);
            cmd.ExecuteNonQuery();
        }
    }

    /// <summary>Références des seuls items « verse », dans l'ordre.</summary>
    public List<string> GetVerseReferences(long programId) =>
        GetItems(programId)
            .Where(i => i.Type == "verse")
            .Select(i => i.Reference)
            .Where(r => !string.IsNullOrWhiteSpace(r))
            .ToList();
}
