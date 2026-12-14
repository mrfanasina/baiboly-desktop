using System.Text.Json;
using System.Text.Json.Nodes;
using BaibolyDesktop.Models;

namespace BaibolyDesktop.Data;

/// <summary>
/// Import / export JSON du programme de culte (schéma « litorjia/1 »),
/// porté de com.fa.baiboly.data.litorjia.LitorjiaJsonService.
/// L'import traite l'entrée comme une donnée non fiable : taille bornée,
/// profondeur limitée, type inconnu converti en custom, livre inconnu
/// signalé dans le rapport.
/// </summary>
public static class LitorjiaJsonService
{
    public const string Schema = "litorjia/1";
    private const int MaxDepth = 8;

    public sealed class Warning
    {
        public string Path { get; init; } = "";
        public string Reason { get; init; } = "";
    }

    public sealed class Report
    {
        public bool Ok { get; set; }
        public string? Error { get; set; }
        public List<Warning> Warnings { get; } = new();
        public string Title { get; set; } = "Fivoriana";
        public string? Date { get; set; }
        public string? Template { get; set; }
        public string? Notes { get; set; }
        public LitNode? Root { get; set; }

        public int NodeCount => Root is null ? 0 : 1 + Count(Root);
        private static int Count(LitNode node) => node.Children.Sum(c => 1 + Count(c));
    }

    // =========================================================
    // EXPORT
    // =========================================================

    public static string Export(LitProgram program)
    {
        var root = new JsonObject
        {
            ["schema"] = Schema,
            ["title"] = program.Title ?? "",
            ["date"] = program.ServiceDate,
            ["template"] = program.TemplateId,
            ["nodes"] = NodesToJson(program.Root)
        };
        if (!string.IsNullOrWhiteSpace(program.Notes)) root["notes"] = program.Notes;
        return root.ToJsonString(new JsonSerializerOptions { WriteIndented = true });
    }

    private static JsonArray NodesToJson(LitNode? root)
    {
        var array = new JsonArray();
        if (root is null) return array;
        foreach (var child in root.Children) array.Add(NodeToJson(child));
        return array;
    }

    private static JsonObject NodeToJson(LitNode node)
    {
        var obj = new JsonObject { ["type"] = node.Type };
        if (!string.IsNullOrWhiteSpace(node.Title)) obj["title"] = node.Title;

        switch (node.Type)
        {
            case LitNode.TypeHymn:
            {
                var hymn = new JsonObject();
                if (!string.IsNullOrWhiteSpace(node.HymnBook)) hymn["book"] = node.HymnBook;
                if (node.HymnNumber is not null) hymn["number"] = node.HymnNumber.Value;
                if (node.HymnStanzas.Count > 0)
                {
                    var stanzas = new JsonArray();
                    foreach (var stanza in node.HymnStanzas) stanzas.Add(stanza);
                    hymn["stanzas"] = stanzas;
                }
                if (!string.IsNullOrWhiteSpace(node.HymnLabel)) hymn["label"] = node.HymnLabel;
                obj["hymn"] = hymn;
                break;
            }
            case LitNode.TypeBible:
            {
                var refs = new JsonArray();
                foreach (var reference in node.BibleRefs)
                {
                    var item = new JsonObject
                    {
                        ["book"] = reference.Book,
                        ["chapter"] = int.TryParse(reference.Chapter, out var chapter) ? chapter : 0
                    };
                    var ranges = new JsonArray();
                    var range = new JsonObject();
                    if (!string.IsNullOrWhiteSpace(reference.From)) range["from"] = reference.From;
                    if (!string.IsNullOrWhiteSpace(reference.To)) range["to"] = reference.To;
                    ranges.Add(range);
                    item["ranges"] = ranges;
                    refs.Add(item);
                }
                obj["bible"] = refs;
                break;
            }
            case LitNode.TypePrayer:
                if (!string.IsNullOrWhiteSpace(node.PrayerKind)) obj["prayerKind"] = node.PrayerKind;
                if (!string.IsNullOrWhiteSpace(node.Note)) obj["note"] = node.Note;
                break;
            case LitNode.TypeCreed:
                if (node.CreedVersion is not null)
                    obj["creed"] = new JsonObject { ["version"] = node.CreedVersion.Value };
                break;
            case LitNode.TypeChoir:
            case LitNode.TypeText:
            case LitNode.TypeOffering:
            case LitNode.TypeCustom:
                if (!string.IsNullOrWhiteSpace(node.Body)) obj["body"] = node.Body;
                if (!string.IsNullOrWhiteSpace(node.Note)) obj["note"] = node.Note;
                break;
        }

        if (node.Children.Count > 0)
        {
            var children = new JsonArray();
            foreach (var child in node.Children) children.Add(NodeToJson(child));
            obj["children"] = children;
        }
        return obj;
    }

    // =========================================================
    // IMPORT
    // =========================================================

    public static Report Parse(string? raw)
    {
        var report = new Report();
        if (string.IsNullOrWhiteSpace(raw))
        {
            report.Error = "Foana ny JSON — apetaho ny valin'ny AI.";
            return report;
        }
        if (raw.Length > 1024 * 1024)
        {
            report.Error = "Lehibe loatra ny fichier (> 1 Mo).";
            return report;
        }

        try
        {
            var cleaned = ExtractObject(raw);
            if (JsonNode.Parse(cleaned) is not JsonObject root)
            {
                report.Error = "Tsy sampana JSON ny votoaty.";
                return report;
            }

            var schema = root["schema"]?.ToString();
            if (!string.IsNullOrWhiteSpace(schema) && schema != Schema)
                report.Warnings.Add(new Warning { Path = "schema", Reason = $"Schema hafa: {schema}" });

            report.Title = root["title"]?.ToString() is { Length: > 0 } title
                ? title
                : "Fivoriana";
            report.Date = root["date"]?.ToString();
            report.Template = root["template"]?.ToString();
            report.Notes = root["notes"]?.ToString();

            var rootNode = new LitNode
            {
                Id = Guid.NewGuid().ToString(),
                Type = LitNode.TypeSection,
                Title = report.Title,
                Origin = LitNode.OriginImport
            };

            if (root["nodes"] is JsonArray nodes)
                ExpandArray(nodes, rootNode, "nodes", 0, report);
            else if (root["children"] is JsonArray children)
                ExpandArray(children, rootNode, "children", 0, report);

            rootNode.Reassign();
            report.Root = rootNode;
            report.Ok = true;
        }
        catch (JsonException)
        {
            report.Error = "JSON tsy mety — adikao indray ny valin'ny AI " +
                           "(tsy misy soratra aloha na aoriana).";
        }
        catch (Exception ex)
        {
            report.Error = "Tsy azo vakina: " + ex.Message;
        }
        return report;
    }

    private static void ExpandArray(JsonArray array, LitNode parent, string path,
                                    int depth, Report report)
    {
        if (depth > MaxDepth)
        {
            report.Warnings.Add(new Warning { Path = path, Reason = "Halalin'ny arbre mihoatra ny fetra" });
            return;
        }

        var index = 0;
        foreach (var item in array)
        {
            var itemPath = $"{path}[{index++}]";
            if (item is not JsonObject obj) continue;

            var type = obj["type"]?.ToString() ?? LitNode.TypeCustom;
            if (!LitNode.AllTypes.Contains(type))
            {
                report.Warnings.Add(new Warning
                {
                    Path = itemPath,
                    Reason = $"Type tsy fantatra « {type} » → custom"
                });
                type = LitNode.TypeCustom;
            }

            var node = new LitNode
            {
                Id = Guid.NewGuid().ToString(),
                Type = type,
                Title = obj["title"]?.ToString(),
                Hidden = obj["hidden"]?.GetValue<bool>() ?? false,
                Origin = LitNode.OriginImport,
                Position = parent.Children.Count
            };

            switch (type)
            {
                case LitNode.TypeHymn:
                    node.Payload = ReadHymn(obj, itemPath, report);
                    break;
                case LitNode.TypeBible:
                    node.Payload = ReadBible(obj, itemPath, report);
                    break;
                case LitNode.TypePrayer:
                    node.Payload = LitPayload.Prayer(
                        obj["prayerKind"]?.ToString() ?? obj["kind"]?.ToString(),
                        obj["note"]?.ToString());
                    break;
                case LitNode.TypeCreed:
                    node.Payload = LitPayload.Creed(
                        obj["creed"]?["version"]?.GetValue<int>()
                        ?? (int.TryParse(obj["version"]?.ToString(), out var v) ? v : null));
                    break;
                default:
                    node.Payload = LitPayload.Body(obj["body"]?.ToString());
                    if (!string.IsNullOrWhiteSpace(obj["note"]?.ToString()))
                        node.Payload = LitPayload.Prayer(null, obj["note"]?.ToString());
                    break;
            }

            // Payload interne déjà fourni (réimport d'un export direct).
            if (!string.IsNullOrWhiteSpace(obj["payload"]?.ToString()))
                node.Payload = obj["payload"]!.ToString();

            parent.Children.Add(node);

            if (obj["children"] is JsonArray children)
                ExpandArray(children, node, itemPath + ".children", depth + 1, report);
        }
    }

    private static string ReadHymn(JsonObject obj, string path, Report report)
    {
        var hymn = obj["hymn"] as JsonObject ?? obj;
        var book = hymn["book"]?.ToString() ?? "";
        var numberRaw = hymn["number"]?.ToString();
        int? number = int.TryParse(numberRaw, out var n) ? n : null;

        var stanzas = new List<int>();
        if (hymn["stanzas"] is JsonArray array)
        {
            foreach (var item in array)
                if (int.TryParse(item?.ToString(), out var stanza)) stanzas.Add(stanza);
        }

        if (number is null)
            report.Warnings.Add(new Warning { Path = path, Reason = "Hira tsy misy laharana" });
        return LitPayload.Hymn(book, number, stanzas, hymn["label"]?.ToString());
    }

    private static string ReadBible(JsonObject obj, string path, Report report)
    {
        var refs = new List<LitBibleRef>();
        var source = obj["bible"] as JsonArray ?? obj["refs"] as JsonArray;

        if (source is not null)
        {
            foreach (var item in source)
            {
                if (item is not JsonObject reference) continue;
                var book = reference["book"]?.ToString() ?? reference["bookName"]?.ToString() ?? "";

                if (reference["ranges"] is JsonArray ranges)
                {
                    foreach (var rangeItem in ranges)
                    {
                        var range = rangeItem as JsonObject ?? new JsonObject();
                        refs.Add(new LitBibleRef
                        {
                            Book = book,
                            BookNumber = BibleRefParser.ResolveBookNumber(book),
                            Chapter = reference["chapter"]?.ToString(),
                            From = range["from"]?.ToString(),
                            To = range["to"]?.ToString(),
                            Label = reference["label"]?.ToString()
                        });
                    }
                }
                else
                {
                    refs.Add(new LitBibleRef
                    {
                        Book = book,
                        BookNumber = BibleRefParser.ResolveBookNumber(book),
                        Chapter = reference["chapter"]?.ToString(),
                        From = reference["from"]?.ToString(),
                        To = reference["to"]?.ToString(),
                        Label = reference["label"]?.ToString()
                    });
                }
            }
        }
        else if (!string.IsNullOrWhiteSpace(obj["reading"]?.ToString()))
        {
            refs.AddRange(LitorjiaRepository.ParseReading(obj["reading"]!.ToString()));
        }

        foreach (var reference in refs)
        {
            if (string.IsNullOrWhiteSpace(reference.Book) ||
                BibleRefParser.ResolveBookNumber(reference.Book) is null)
            {
                report.Warnings.Add(new Warning
                {
                    Path = path,
                    Reason = $"Boky tsy fantatra: {reference.Book}"
                });
            }
        }

        return LitPayload.Bible(refs);
    }

    /// <summary>Extrait l'objet JSON même si l'IA ajoute du texte autour.</summary>
    private static string ExtractObject(string raw)
    {
        var start = raw.IndexOf('{');
        var end = raw.LastIndexOf('}');
        return start >= 0 && end > start ? raw[start..(end + 1)] : raw;
    }
}
