using BaibolyDesktop.Models;
using Microsoft.Data.Sqlite;

namespace BaibolyDesktop.Data;

/// <summary>
/// Portage de com.fa.baiboly.data.litorjia.LitorjiaRepository /
/// ProgramGenerator. Base séparée `litorjia.db` (même schéma que le
/// mobile) : programmes, nœuds et catalogue de gabarits.
/// </summary>
public class LitorjiaRepository
{
    private readonly string _path;
    private readonly BibleDatabase _bible = new();

    public LitorjiaRepository(string? dbPath = null)
    {
        _path = dbPath ?? Path.Combine(
            Path.GetDirectoryName(BibleDatabase.DefaultPath) ?? ".",
            "litorjia.db");

        var directory = Path.GetDirectoryName(_path);
        if (!string.IsNullOrEmpty(directory)) Directory.CreateDirectory(directory);

        EnsureSchema();
        SeedTemplates();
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
            CREATE TABLE IF NOT EXISTS program_template (
                id TEXT PRIMARY KEY,
                label TEXT NOT NULL,
                kind TEXT NOT NULL,
                rank INTEGER NOT NULL,
                tree TEXT NOT NULL
            );
            CREATE TABLE IF NOT EXISTS program (
                id TEXT PRIMARY KEY,
                title TEXT NOT NULL,
                service_date TEXT,
                template_id TEXT NOT NULL,
                notes TEXT,
                created_at INTEGER NOT NULL,
                updated_at INTEGER NOT NULL
            );
            CREATE TABLE IF NOT EXISTS program_node (
                id TEXT PRIMARY KEY,
                program_id TEXT NOT NULL,
                parent_id TEXT,
                position INTEGER NOT NULL,
                type TEXT NOT NULL,
                title TEXT,
                payload TEXT,
                hidden INTEGER NOT NULL DEFAULT 0,
                origin TEXT NOT NULL DEFAULT 'manual',
                role TEXT
            );
            CREATE INDEX IF NOT EXISTS idx_node_parent
                ON program_node(program_id, parent_id, position);
            """;
        cmd.ExecuteNonQuery();
    }

    private void SeedTemplates()
    {
        var theme = TodayLohahevitra();
        try
        {
            using var db = Open();
            foreach (var template in TemplateCatalog.Catalog)
            {
                var check = db.CreateCommand();
                check.CommandText = "SELECT 1 FROM program_template WHERE id = $id";
                check.Parameters.AddWithValue("$id", template.Id);
                if (check.ExecuteScalar() is not null) continue;

                var tree = TemplateCatalog.Tree(template.Id, theme);
                if (tree is null) continue;

                var insert = db.CreateCommand();
                insert.CommandText = """
                    INSERT INTO program_template (id, label, kind, rank, tree)
                    VALUES ($id, $label, $kind, $rank, $tree)
                    """;
                insert.Parameters.AddWithValue("$id", template.Id);
                insert.Parameters.AddWithValue("$label", template.Label);
                insert.Parameters.AddWithValue("$kind", template.Kind);
                insert.Parameters.AddWithValue("$rank", template.Rank);
                insert.Parameters.AddWithValue("$tree", tree);
                insert.ExecuteNonQuery();
            }
        }
        catch
        {
            // Catalogue indisponible : la liste vide est gérée par l'UI.
        }
    }

    /// <summary>Lohahevitra du mois courant (table perikopa / themes).</summary>
    public string TodayLohahevitra()
    {
        try { return _bible.GetMonthTheme(DateOnly.FromDateTime(DateTime.Today)) ?? ""; }
        catch { return ""; }
    }

    // =========================================================
    // GABARITS
    // =========================================================

    public List<LitTemplateInfo> Templates()
    {
        var list = new List<LitTemplateInfo>();
        try
        {
            using var db = Open();
            var cmd = db.CreateCommand();
            cmd.CommandText = """
                SELECT id, label, kind, rank FROM program_template
                ORDER BY CASE kind WHEN 'litorjia' THEN 0 ELSE 1 END, rank
                """;
            using var reader = cmd.ExecuteReader();
            while (reader.Read())
            {
                list.Add(new LitTemplateInfo
                {
                    Id = reader.GetString(0),
                    Label = reader.IsDBNull(1) ? "" : reader.GetString(1),
                    Kind = reader.IsDBNull(2) ? "level" : reader.GetString(2),
                    Rank = reader.IsDBNull(3) ? 0 : reader.GetInt32(3)
                });
            }
        }
        catch { }
        return list;
    }

    public string? TemplateLabel(string? id)
    {
        if (string.IsNullOrWhiteSpace(id)) return null;
        try
        {
            using var db = Open();
            var cmd = db.CreateCommand();
            cmd.CommandText = "SELECT label FROM program_template WHERE id = $id";
            cmd.Parameters.AddWithValue("$id", id);
            return cmd.ExecuteScalar() as string;
        }
        catch { return null; }
    }

    public string? TemplateTree(string? id)
    {
        if (string.IsNullOrWhiteSpace(id)) return null;
        try
        {
            using var db = Open();
            var cmd = db.CreateCommand();
            cmd.CommandText = "SELECT tree FROM program_template WHERE id = $id";
            cmd.Parameters.AddWithValue("$id", id);
            var tree = cmd.ExecuteScalar() as string;
            return TemplateCatalog.WithLohahevitra(tree, TodayLohahevitra());
        }
        catch { return null; }
    }

    // =========================================================
    // PROGRAMMES
    // =========================================================

    public List<LitProgram> GetAllPrograms()
    {
        var programs = new List<LitProgram>();
        try
        {
            using var db = Open();
            var cmd = db.CreateCommand();
            cmd.CommandText = """
                SELECT id, title, service_date, template_id, notes, created_at, updated_at
                FROM program ORDER BY updated_at DESC
                """;
            using var reader = cmd.ExecuteReader();
            while (reader.Read())
            {
                programs.Add(new LitProgram
                {
                    Id = reader.GetString(0),
                    Title = reader.IsDBNull(1) ? "Fivoriana" : reader.GetString(1),
                    ServiceDate = reader.IsDBNull(2) ? null : reader.GetString(2),
                    TemplateId = reader.IsDBNull(3) ? null : reader.GetString(3),
                    Notes = reader.IsDBNull(4) ? null : reader.GetString(4),
                    CreatedAt = reader.GetInt64(5),
                    UpdatedAt = reader.GetInt64(6)
                });
            }
        }
        catch { }
        return programs;
    }

    public LitProgram? GetProgram(string? id)
    {
        if (string.IsNullOrWhiteSpace(id)) return null;
        try
        {
            using var db = Open();
            var cmd = db.CreateCommand();
            cmd.CommandText = """
                SELECT id, title, service_date, template_id, notes, created_at, updated_at
                FROM program WHERE id = $id
                """;
            cmd.Parameters.AddWithValue("$id", id);
            using var reader = cmd.ExecuteReader();
            if (!reader.Read()) return null;

            var program = new LitProgram
            {
                Id = reader.GetString(0),
                Title = reader.IsDBNull(1) ? "Fivoriana" : reader.GetString(1),
                ServiceDate = reader.IsDBNull(2) ? null : reader.GetString(2),
                TemplateId = reader.IsDBNull(3) ? null : reader.GetString(3),
                Notes = reader.IsDBNull(4) ? null : reader.GetString(4),
                CreatedAt = reader.GetInt64(5),
                UpdatedAt = reader.GetInt64(6)
            };
            program.Root = LoadRoot(db, program.Id, program.Title);
            return program;
        }
        catch { return null; }
    }

    /// <summary>Crée un programme vide (sans gabarit).</summary>
    public LitProgram CreateProgram(string title, string? date, string? templateId, string? notes)
    {
        var now = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        var program = new LitProgram
        {
            Id = Guid.NewGuid().ToString(),
            Title = string.IsNullOrWhiteSpace(title) ? "Fivoriana" : title.Trim(),
            ServiceDate = date,
            TemplateId = templateId ?? "level-2",
            Notes = notes,
            CreatedAt = now,
            UpdatedAt = now
        };
        InsertProgram(program);
        return program;
    }

    /// <summary>
    /// Génère un programme complet depuis un gabarit, remplit les lectures
    /// du perikopa de la date et applique la version du credo.
    /// </summary>
    public LitProgram? CreateFromTemplate(string title, string? date, string templateId)
    {
        var treeJson = TemplateTree(templateId);
        if (string.IsNullOrWhiteSpace(treeJson)) return null;

        var program = CreateProgram(title, date, templateId, null);
        var root = Instantiate(treeJson, program.Title);
        if (root is null || root.Children.Count == 0)
        {
            DeleteProgram(program.Id);
            return null;
        }

        FillPerikopa(root, date);
        ApplyCreedVersions(root, TemplateCatalog.DefaultCreedVersion(templateId));
        program.Root = root;
        SaveTree(program, root);
        return program;
    }

    public void RenameProgram(string id, string title, string? date)
    {
        using var db = Open();
        var cmd = db.CreateCommand();
        cmd.CommandText = """
            UPDATE program SET title = $title, service_date = $date, updated_at = $updated
            WHERE id = $id
            """;
        cmd.Parameters.AddWithValue("$title",
            string.IsNullOrWhiteSpace(title) ? "Fivoriana" : title.Trim());
        cmd.Parameters.AddWithValue("$date", (object?)date ?? DBNull.Value);
        cmd.Parameters.AddWithValue("$updated", DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());
        cmd.Parameters.AddWithValue("$id", id);
        cmd.ExecuteNonQuery();
    }

    public void DeleteProgram(string id)
    {
        using var db = Open();
        var cmd = db.CreateCommand();
        cmd.CommandText = """
            DELETE FROM program_node WHERE program_id = $id;
            DELETE FROM program WHERE id = $id;
            """;
        cmd.Parameters.AddWithValue("$id", id);
        cmd.ExecuteNonQuery();
    }

    public LitProgram? DuplicateProgram(string id, string? title = null)
    {
        var source = GetProgram(id);
        if (source is null) return null;

        var copy = CreateProgram(title ?? source.Title + " (copie)",
            source.ServiceDate, source.TemplateId, source.Notes);
        if (source.Root is not null)
        {
            copy.Root = source.Root.Clone();
            SaveTree(copy, copy.Root);
        }
        return copy;
    }

    private void InsertProgram(LitProgram program)
    {
        using var db = Open();
        var cmd = db.CreateCommand();
        cmd.CommandText = """
            INSERT INTO program
                (id, title, service_date, template_id, notes, created_at, updated_at)
            VALUES
                ($id, $title, $date, $template, $notes, $created, $updated)
            """;
        cmd.Parameters.AddWithValue("$id", program.Id);
        cmd.Parameters.AddWithValue("$title", program.Title);
        cmd.Parameters.AddWithValue("$date", (object?)program.ServiceDate ?? DBNull.Value);
        cmd.Parameters.AddWithValue("$template", (object?)program.TemplateId ?? DBNull.Value);
        cmd.Parameters.AddWithValue("$notes", (object?)program.Notes ?? DBNull.Value);
        cmd.Parameters.AddWithValue("$created", program.CreatedAt);
        cmd.Parameters.AddWithValue("$updated", program.UpdatedAt);
        cmd.ExecuteNonQuery();
    }

    // =========================================================
    // ARBRE
    // =========================================================

    private static LitNode? LoadRoot(SqliteConnection db, string programId, string programTitle)
    {
        var all = new List<LitNode>();
        var cmd = db.CreateCommand();
        cmd.CommandText = """
            SELECT id, parent_id, position, type, title, payload, hidden, origin, role
            FROM program_node WHERE program_id = $program ORDER BY position ASC
            """;
        cmd.Parameters.AddWithValue("$program", programId);

        using (var reader = cmd.ExecuteReader())
        {
            while (reader.Read())
            {
                all.Add(new LitNode
                {
                    Id = reader.GetString(0),
                    ParentId = reader.IsDBNull(1) ? null : reader.GetString(1),
                    Position = reader.IsDBNull(2) ? 0 : reader.GetInt32(2),
                    Type = reader.IsDBNull(3) ? LitNode.TypeCustom : reader.GetString(3),
                    Title = reader.IsDBNull(4) ? null : reader.GetString(4),
                    Payload = reader.IsDBNull(5) ? null : reader.GetString(5),
                    Hidden = !reader.IsDBNull(6) && reader.GetInt64(6) != 0,
                    Origin = reader.IsDBNull(7) ? LitNode.OriginManual : reader.GetString(7),
                    Role = reader.IsDBNull(8) ? null : reader.GetString(8)
                });
            }
        }

        var byId = all.ToDictionary(n => n.Id);
        var roots = new List<LitNode>();
        foreach (var node in all)
        {
            if (node.ParentId is not null && byId.TryGetValue(node.ParentId, out var parent))
                parent.Children.Add(node);
            else
                roots.Add(node);
        }

        if (roots.Count == 1) return roots[0];
        if (roots.Count == 0) return null;

        // Réparation des anciens programmes à racines multiples.
        var root = roots.FirstOrDefault(n =>
            n.Type == LitNode.TypeSection && n.Title == programTitle);
        if (root is null)
        {
            root = new LitNode
            {
                Id = "root-" + programId,
                Type = LitNode.TypeSection,
                Origin = LitNode.OriginTemplate,
                Title = programTitle
            };
        }
        foreach (var node in roots)
        {
            if (ReferenceEquals(node, root)) continue;
            node.ParentId = root.Id;
            root.Children.Add(node);
        }
        for (var i = 0; i < root.Children.Count; i++) root.Children[i].Position = i;
        return root;
    }

    /// <summary>Réécrit tout l'arbre dans une transaction.</summary>
    public void SaveTree(LitProgram program, LitNode? root)
    {
        using var db = Open();
        using var transaction = db.BeginTransaction();
        try
        {
            var delete = db.CreateCommand();
            delete.Transaction = transaction;
            delete.CommandText = "DELETE FROM program_node WHERE program_id = $id";
            delete.Parameters.AddWithValue("$id", program.Id);
            delete.ExecuteNonQuery();

            if (root is not null) InsertTree(db, transaction, program.Id, root, null);

            var touch = db.CreateCommand();
            touch.Transaction = transaction;
            touch.CommandText = "UPDATE program SET updated_at = $updated WHERE id = $id";
            touch.Parameters.AddWithValue("$updated", DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());
            touch.Parameters.AddWithValue("$id", program.Id);
            touch.ExecuteNonQuery();

            transaction.Commit();
        }
        catch
        {
            transaction.Rollback();
            throw;
        }
    }

    private static void InsertTree(SqliteConnection db, SqliteTransaction tx,
                                   string programId, LitNode node, string? parentId)
    {
        if (string.IsNullOrWhiteSpace(node.Id)) node.Id = Guid.NewGuid().ToString();
        node.ParentId = parentId;

        var cmd = db.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = """
            INSERT OR REPLACE INTO program_node
                (id, program_id, parent_id, position, type, title, payload, hidden, origin, role)
            VALUES
                ($id, $program, $parent, $position, $type, $title, $payload, $hidden, $origin, $role)
            """;
        cmd.Parameters.AddWithValue("$id", node.Id);
        cmd.Parameters.AddWithValue("$program", programId);
        cmd.Parameters.AddWithValue("$parent", (object?)parentId ?? DBNull.Value);
        cmd.Parameters.AddWithValue("$position", node.Position);
        cmd.Parameters.AddWithValue("$type", node.Type);
        cmd.Parameters.AddWithValue("$title", (object?)node.Title ?? DBNull.Value);
        cmd.Parameters.AddWithValue("$payload", node.Payload ?? "");
        cmd.Parameters.AddWithValue("$hidden", node.Hidden ? 1 : 0);
        cmd.Parameters.AddWithValue("$origin", node.Origin ?? LitNode.OriginManual);
        cmd.Parameters.AddWithValue("$role", (object?)node.Role ?? DBNull.Value);
        cmd.ExecuteNonQuery();

        for (var i = 0; i < node.Children.Count; i++)
        {
            node.Children[i].Position = i;
            InsertTree(db, tx, programId, node.Children[i], node.Id);
        }
    }

    // =========================================================
    // GÉNÉRATION
    // =========================================================

    public static LitNode? Instantiate(string treeJson, string title)
    {
        try
        {
            if (System.Text.Json.Nodes.JsonNode.Parse(treeJson)
                is not System.Text.Json.Nodes.JsonArray array) return null;

            var root = new LitNode
            {
                Id = Guid.NewGuid().ToString(),
                Type = LitNode.TypeSection,
                Title = title,
                Origin = LitNode.OriginTemplate
            };

            foreach (var item in array)
            {
                if (item is not System.Text.Json.Nodes.JsonObject obj) continue;
                var child = Expand(obj);
                if (child is null) continue;
                child.Position = root.Children.Count;
                root.Children.Add(child);
            }
            root.Reassign();
            return root;
        }
        catch { return null; }
    }

    private static LitNode? Expand(System.Text.Json.Nodes.JsonObject obj)
    {
        var type = obj["type"]?.ToString() ?? LitNode.TypeCustom;
        if (!LitNode.AllTypes.Contains(type)) type = LitNode.TypeCustom;

        var node = new LitNode
        {
            Id = Guid.NewGuid().ToString(),
            Type = type,
            Title = obj["title"]?.ToString(),
            Payload = obj["payload"]?.ToString() ?? "",
            Origin = LitNode.OriginTemplate,
            Role = ExtractRole(obj["payload"]?.ToString())
        };
        if (node.Role is not null) node.Payload = StripRole(node.Payload);

        if (obj["children"] is System.Text.Json.Nodes.JsonArray children)
        {
            foreach (var item in children)
            {
                if (item is not System.Text.Json.Nodes.JsonObject childObj) continue;
                var child = Expand(childObj);
                if (child is null) continue;
                child.Position = node.Children.Count;
                node.Children.Add(child);
            }
        }
        return node;
    }

    private static string? ExtractRole(string? payload)
    {
        if (string.IsNullOrWhiteSpace(payload)) return null;
        try
        {
            if (System.Text.Json.Nodes.JsonNode.Parse(payload)
                is System.Text.Json.Nodes.JsonObject obj)
                return obj["role"]?.ToString();
        }
        catch { }
        return null;
    }

    private static string StripRole(string? payload)
    {
        if (string.IsNullOrWhiteSpace(payload)) return "";
        try
        {
            if (System.Text.Json.Nodes.JsonNode.Parse(payload)
                is System.Text.Json.Nodes.JsonObject obj)
            {
                obj.Remove("role");
                return obj.ToJsonString();
            }
        }
        catch { }
        return payload;
    }

    /// <summary>Remplit le nœud « Vakiteny » avec le perikopa de la date.</summary>
    private void FillPerikopa(LitNode root, string? date)
    {
        var readings = FindRole(root, LitNode.RoleReadings);
        if (readings is null) return;

        DateOnly day;
        if (string.IsNullOrWhiteSpace(date) || !DateOnly.TryParse(date, out day))
            day = DateOnly.FromDateTime(DateTime.Today);

        var perikopa = _bible.GetPerikopa(day);
        if (perikopa.Readings.Count == 0) return;

        readings.Children.Clear();
        var position = 0;
        foreach (var raw in perikopa.Readings)
        {
            foreach (var reference in ParseReading(raw))
            {
                readings.Children.Add(new LitNode
                {
                    Id = Guid.NewGuid().ToString(),
                    ParentId = readings.Id,
                    Position = position++,
                    Type = LitNode.TypeBible,
                    Title = reference.Label,
                    Payload = LitPayload.Bible(new[] { reference }),
                    Origin = LitNode.OriginCalendar
                });
            }
        }
    }

    /// <summary>Découpe « Salamo 138:1-6 » ou « Lio 2:39b,42 » en refs.</summary>
    public static List<LitBibleRef> ParseReading(string? raw)
    {
        var result = new List<LitBibleRef>();
        if (string.IsNullOrWhiteSpace(raw)) return result;

        var parsed = BibleRefParser.Parse(raw);
        if (parsed is null)
        {
            result.Add(new LitBibleRef { Book = raw.Trim() });
            return result;
        }

        var book = BibleRefParser.ShortNameOf(parsed.BookNumber);
        var label = raw.Trim();

        if (parsed.DiscreteVerses is { Count: > 0 })
        {
            for (var i = 0; i < parsed.DiscreteVerses.Count; i++)
            {
                var from = parsed.DiscreteVerses[i].ToString();
                var letter = parsed.DiscreteLetters?.ElementAtOrDefault(i);
                if (letter is not null) from += letter;
                result.Add(new LitBibleRef
                {
                    Book = book,
                    BookNumber = parsed.BookNumber,
                    Chapter = parsed.StartChapter.ToString(),
                    From = from,
                    Label = label
                });
            }
            return result;
        }

        var reference = new LitBibleRef
        {
            Book = book,
            BookNumber = parsed.BookNumber,
            Chapter = parsed.StartChapter.ToString(),
            Label = label
        };

        if (parsed.EndChapter != parsed.StartChapter)
        {
            reference.From = $"{parsed.StartChapter}.{parsed.StartVerse}";
            reference.To = $"{parsed.EndChapter}.{parsed.EndVerse}";
        }
        else
        {
            reference.From = parsed.EndVerse >= 999 ? null : parsed.StartVerse.ToString();
            reference.To = parsed.EndVerse >= 999 || parsed.EndVerse == parsed.StartVerse
                ? null
                : parsed.EndVerse.ToString();
        }
        result.Add(reference);
        return result;
    }

    private static void ApplyCreedVersions(LitNode root, int version)
    {
        foreach (var node in Collect(root))
        {
            if (node.Type != LitNode.TypeCreed) continue;
            var current = node.CreedVersion;
            if (current is null or < 1 or > 4)
                node.Payload = LitPayload.Creed(version);
        }
    }

    private static IEnumerable<LitNode> Collect(LitNode node)
    {
        foreach (var child in node.Children)
        {
            yield return child;
            foreach (var descendant in Collect(child)) yield return descendant;
        }
    }

    public static LitNode? FindRole(LitNode root, string role)
    {
        foreach (var child in root.Children)
        {
            if (child.Role == role) return child;
            var found = FindRole(child, role);
            if (found is not null) return found;
        }
        return null;
    }
}
