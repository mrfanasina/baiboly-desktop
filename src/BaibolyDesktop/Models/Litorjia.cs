using System.Text.Json;
using System.Text.Json.Nodes;
using BaibolyDesktop.Data;

namespace BaibolyDesktop.Models;

/// <summary>
/// Programme de culte du module Litorjia : un arbre de nœuds rattaché à
/// une date et à un gabarit. Mêmes tables (litorjia.db) que le mobile.
/// </summary>
public class LitProgram
{
    public string Id { get; set; } = "";
    public string Title { get; set; } = "Fivoriana";
    public string? ServiceDate { get; set; }
    public string? TemplateId { get; set; }
    public string? Notes { get; set; }
    public long CreatedAt { get; set; }
    public long UpdatedAt { get; set; }
    public LitNode? Root { get; set; }

    public string DateLabel => string.IsNullOrWhiteSpace(ServiceDate)
        ? ""
        : (DateOnly.TryParse(ServiceDate, out var date)
            ? date.ToString("dd/MM/yyyy")
            : ServiceDate);

    public int NodeCount => Count(Root);
    public int IncompleteCount => CountIncomplete(Root, false);

    public string Summary => NodeCount == 0
        ? "Tsy misy votoaty"
        : IncompleteCount > 0
            ? $"{NodeCount} singa · {IncompleteCount} hamenoana"
            : $"{NodeCount} singa";

    private static int Count(LitNode? node) =>
        node is null ? 0 : 1 + node.Children.Sum(Count);

    private static int CountIncomplete(LitNode? node, bool includeHidden)
    {
        if (node is null) return 0;
        var self = (!node.Hidden || includeHidden) && node.IsIncomplete ? 1 : 0;
        return self + node.Children.Sum(c => CountIncomplete(c, includeHidden));
    }

    /// <summary>Parcours en profondeur dans l'ordre d'affichage.</summary>
    public List<LitNode> Flatten(bool includeHidden = false)
    {
        var result = new List<LitNode>();
        if (Root is not null) Collect(Root, result, 0, includeHidden);
        return result;
    }

    private static void Collect(LitNode node, List<LitNode> output, int depth, bool includeHidden)
    {
        node.Depth = depth;
        if (includeHidden || !node.Hidden) output.Add(node);
        foreach (var child in node.Children)
        {
            if (!includeHidden && child.Hidden) continue;
            Collect(child, output, depth + 1, includeHidden);
        }
    }

    public string Initial => string.IsNullOrWhiteSpace(Title)
        ? "?"
        : Title.Trim()[..1].ToUpperInvariant();
}

/// <summary>
/// Nœud d'un programme de culte : type, titre, payload JSON et enfants.
/// Portage de com.fa.baiboly.data.litorjia.ProgramNode.
/// </summary>
public class LitNode
{
    public const string TypeSection = "section";
    public const string TypeTitle = "title";
    public const string TypeHymn = "hymn";
    public const string TypeBible = "bible";
    public const string TypePrayer = "prayer";
    public const string TypeCreed = "creed";
    public const string TypeChoir = "choir";
    public const string TypeText = "text";
    public const string TypeOffering = "offering";
    public const string TypeCustom = "custom";

    public const string OriginTemplate = "template";
    public const string OriginCalendar = "calendar";
    public const string OriginManual = "manual";
    public const string OriginImport = "import";

    public const string RoleReadings = "readings";

    public static readonly string[] AllTypes =
    {
        TypeSection, TypeTitle, TypeHymn, TypeBible, TypePrayer,
        TypeCreed, TypeChoir, TypeText, TypeOffering, TypeCustom
    };

    public string Id { get; set; } = Guid.NewGuid().ToString();
    public string? ParentId { get; set; }
    public int Position { get; set; }
    public string Type { get; set; } = TypeCustom;
    public string? Title { get; set; }
    public string? Payload { get; set; }
    public bool Hidden { get; set; }
    public string Origin { get; set; } = OriginManual;
    public string? Role { get; set; }
    public List<LitNode> Children { get; set; } = new();

    // État de session (pas persisté).
    public bool IsExpanded { get; set; } = true;
    public int Depth { get; set; }

    public bool IsContainer => Type == TypeSection;
    public bool HasChildren => Children.Count > 0;

    public string DisplayTitle =>
        string.IsNullOrWhiteSpace(Title) ? DefaultTitle : Title!.Trim();

    public string DefaultTitle => Type switch
    {
        TypeSection => "Andinin-tsampana",
        TypeTitle => "Lohateny",
        TypeHymn => "Hira",
        TypeBible => "Vakiteny",
        TypePrayer => "Vavaka",
        TypeCreed => "Fanekem-pinoana",
        TypeChoir => "Antsan'ny Salema",
        TypeText => "Lahatsoratra",
        TypeOffering => "Rakitra",
        _ => "Hafa"
    };

    public string Icon => Type switch
    {
        TypeSection => "▾",
        TypeTitle => "T",
        TypeHymn => "♪",
        TypeBible => "B",
        TypePrayer => "✝",
        TypeCreed => "F",
        TypeChoir => "♫",
        TypeText => "≡",
        TypeOffering => "€",
        _ => "•"
    };

    public string TypeColor => Type switch
    {
        TypeSection => "#355C4A",
        TypeTitle => "#5B7C6E",
        TypeHymn => "#C40E5A",
        TypeBible => "#2E7D32",
        TypePrayer => "#0F766E",
        TypeCreed => "#7B1FA2",
        TypeChoir => "#C40E5A",
        TypeText => "#374151",
        TypeOffering => "#B45309",
        _ => "#6B7280"
    };

    // =====================================================
    // LECTURE DU PAYLOAD
    // =====================================================

    private JsonObject? Json
    {
        get
        {
            if (string.IsNullOrWhiteSpace(Payload)) return null;
            try { return JsonNode.Parse(Payload) as JsonObject; }
            catch { return null; }
        }
    }

    private string? JsonString(string key)
    {
        try { return Json?[key]?.GetValue<string>(); }
        catch { return null; }
    }

    private int? JsonInt(string key)
    {
        var raw = JsonString(key);
        return int.TryParse(raw, out var value) ? value : null;
    }

    public string HymnBook => JsonString("book") ?? "";
    public int? HymnNumber => JsonInt("number");
    public string HymnLabel => JsonString("label") ?? "";
    public string PrayerKind => JsonString("kind") ?? "";
    public string Note => JsonString("note") ?? "";
    public int? CreedVersion => JsonInt("version");
    public string Body => JsonString("body") ?? "";

    public List<int> HymnStanzas
    {
        get
        {
            var result = new List<int>();
            try
            {
                if (Json?["stanzas"] is JsonArray array)
                    foreach (var item in array)
                        if (int.TryParse(item?.ToString(), out var n)) result.Add(n);
            }
            catch { }
            return result;
        }
    }

    public List<LitBibleRef> BibleRefs
    {
        get
        {
            var refs = new List<LitBibleRef>();
            try
            {
                if (Json?["refs"] is not JsonArray array) return refs;
                foreach (var item in array)
                {
                    if (item is not JsonObject obj) continue;
                    refs.Add(new LitBibleRef
                    {
                        Book = obj["book"]?.ToString() ?? obj["bookName"]?.ToString() ?? "",
                        BookNumber = int.TryParse(obj["bookNumber"]?.ToString(), out var bn) ? bn : null,
                        Chapter = obj["chapter"]?.ToString(),
                        From = obj["from"]?.ToString(),
                        To = obj["to"]?.ToString(),
                        Label = obj["label"]?.ToString()
                    });
                }
            }
            catch { }
            return refs;
        }
    }

    public string Summary => Type switch
    {
        TypeHymn => HymnNumber is null
            ? "hamenoana"
            : $"{HymnBook} {HymnNumber}" +
              (HymnStanzas.Count > 0 ? " · " + string.Join(",", HymnStanzas) : ""),
        TypeBible => string.Join(" · ", BibleRefs.Select(r => r.Display)),
        TypeCreed => "Fanekem-pinoana" + (CreedVersion is not null ? $" v{CreedVersion}" : ""),
        TypePrayer => PrayerKindLabel(PrayerKind),
        TypeChoir => Body.Length == 0 ? "Hira safidy" : Body,
        TypeText => Body.Length == 0 ? ""
            : Body.Length > 60 ? Body[..60] + "…" : Body,
        _ => ""
    };

    public string DisplaySummary => string.IsNullOrWhiteSpace(Summary)
        ? TypeLabel
        : Summary;

    public string TypeLabel => Type switch
    {
        TypeSection => "Sampana",
        TypeTitle => "Lohateny",
        TypeHymn => "Hira",
        TypeBible => "Vakiteny",
        TypePrayer => "Vavaka",
        TypeCreed => "Fanekem-pinoana",
        TypeChoir => "Antsan'ny Salema",
        TypeText => "Lahatsoratra",
        TypeOffering => "Rakitra",
        _ => "Hafa"
    };

    public bool IsIncomplete => Type switch
    {
        TypeHymn => HymnNumber is null,
        TypeBible => BibleRefs.Count == 0 ||
                     BibleRefs.Any(r => string.IsNullOrWhiteSpace(r.Book) ||
                                        string.IsNullOrWhiteSpace(r.Chapter) ||
                                        BibleRefParser.ResolveBookNumber(r.Book) is null),
        TypeTitle => string.IsNullOrWhiteSpace(Title),
        TypeChoir => string.IsNullOrWhiteSpace(Body),
        _ => false
    };

    public static string PrayerKindLabel(string? kind) => kind switch
    {
        "fiderana" => "Vavaka fiderana",
        "fisaorana" => "Vavaka fisaorana",
        "fangatahana" => "Vavaka fangatahana",
        "keloka" => "Vavaka fianken-keloka",
        "hira" => "Vavaka hira",
        _ => "Vavaka"
    };

    public LitNode Clone(bool newIds = true)
    {
        var copy = new LitNode
        {
            Id = newIds ? Guid.NewGuid().ToString() : Id,
            Type = Type,
            Title = Title,
            Payload = Payload,
            Hidden = Hidden,
            Origin = Origin,
            Role = Role,
            Position = Position
        };
        foreach (var child in Children) copy.Children.Add(child.Clone(newIds));
        return copy;
    }

    /// <summary>Recalcule ids/parents/positions du sous-arbre.</summary>
    public void Reassign(string? parentId = null)
    {
        ParentId = parentId;
        if (string.IsNullOrWhiteSpace(Id)) Id = Guid.NewGuid().ToString();
        for (var i = 0; i < Children.Count; i++)
        {
            Children[i].Position = i;
            Children[i].Reassign(Id);
        }
    }

    public bool Contains(LitNode other)
    {
        foreach (var child in Children)
        {
            if (ReferenceEquals(child, other) || child.Contains(other)) return true;
        }
        return false;
    }

    public LitNode? FindParent(LitNode target)
    {
        foreach (var child in Children)
        {
            if (ReferenceEquals(child, target)) return this;
            var found = child.FindParent(target);
            if (found is not null) return found;
        }
        return null;
    }
}

/// <summary>Référence biblique portée par un nœud « Vakiteny ».</summary>
public class LitBibleRef
{
    public string Book { get; set; } = "";
    public int? BookNumber { get; set; }
    public string? Chapter { get; set; }
    public string? From { get; set; }
    public string? To { get; set; }
    public string? Label { get; set; }

    public string Display
    {
        get
        {
            if (string.IsNullOrWhiteSpace(Book)) return "hamenoana";
            var text = Book;
            if (!string.IsNullOrWhiteSpace(Chapter))
            {
                text += " " + Chapter;
                if (!string.IsNullOrWhiteSpace(From))
                {
                    text += ":" + From;
                    if (!string.IsNullOrWhiteSpace(To) && To != From)
                        text += "-" + To;
                }
            }
            return text;
        }
    }

    /// <summary>Référence complète utilisable par le lecteur.</summary>
    public string Reading => Chapter is null ? Book : Display;
}

/// <summary>Ligne du catalogue des gabarits.</summary>
public class LitTemplateInfo
{
    public string Id { get; init; } = "";
    public string Label { get; init; } = "";
    public string Kind { get; init; } = "level";
    public int Rank { get; init; }

    public string FamilyLabel => Kind == "litorjia" ? "Litorjia" : "Ambaratonga";
}

/// <summary>Constructeurs de payloads (mêmes clés JSON que le mobile).</summary>
public static class LitPayload
{
    public static string Hymn(string book, int? number, IEnumerable<int>? stanzas, string? label = null)
    {
        var obj = new JsonObject { ["book"] = book };
        if (number is not null) obj["number"] = number.Value;
        var array = new JsonArray();
        if (stanzas is not null)
            foreach (var stanza in stanzas) array.Add(stanza);
        obj["stanzas"] = array;
        if (!string.IsNullOrWhiteSpace(label)) obj["label"] = label;
        return obj.ToJsonString();
    }

    public static string Bible(IEnumerable<LitBibleRef> refs)
    {
        var array = new JsonArray();
        foreach (var reference in refs)
        {
            var obj = new JsonObject();
            if (!string.IsNullOrWhiteSpace(reference.Book)) obj["book"] = reference.Book;
            if (reference.BookNumber is not null) obj["bookNumber"] = reference.BookNumber.Value;
            if (!string.IsNullOrWhiteSpace(reference.Chapter)) obj["chapter"] = reference.Chapter;
            if (!string.IsNullOrWhiteSpace(reference.From)) obj["from"] = reference.From;
            if (!string.IsNullOrWhiteSpace(reference.To)) obj["to"] = reference.To;
            if (!string.IsNullOrWhiteSpace(reference.Label)) obj["label"] = reference.Label;
            array.Add(obj);
        }
        return new JsonObject { ["refs"] = array }.ToJsonString();
    }

    public static string Prayer(string? kind, string? note = null)
    {
        var obj = new JsonObject();
        if (!string.IsNullOrWhiteSpace(kind)) obj["kind"] = kind;
        if (!string.IsNullOrWhiteSpace(note)) obj["note"] = note;
        return obj.ToJsonString();
    }

    public static string Creed(int? version)
    {
        var obj = new JsonObject();
        if (version is not null) obj["version"] = version.Value;
        return obj.ToJsonString();
    }

    public static string Body(string? body)
    {
        var obj = new JsonObject();
        if (!string.IsNullOrWhiteSpace(body)) obj["body"] = body;
        return obj.ToJsonString();
    }
}
