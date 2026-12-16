using System.Text.Json;
using System.Text.Json.Nodes;
using BaibolyDesktop.Models;

namespace BaibolyDesktop.Data;

/// <summary>
/// Catalogue des gabarits du programme de culte (Litorjia I-III et
/// niveaux 1-4), porté de com.fa.baiboly.data.litorjia.TemplateCatalog.
/// Chaque arbre est une liste JSON de briques réutilisables, stockée dans
/// la table program_template (modifiable sans mise à jour de l'app).
/// </summary>
public static class TemplateCatalog
{
    public const string DefaultTitle = "Mivavaha mandrakariva";

    public static List<LitTemplateInfo> Catalog => new()
    {
        new LitTemplateInfo { Id = "litorjia-1", Label = "Litorjia I", Kind = "litorjia", Rank = 1 },
        new LitTemplateInfo { Id = "litorjia-2", Label = "Litorjia II", Kind = "litorjia", Rank = 2 },
        new LitTemplateInfo { Id = "litorjia-3", Label = "Litorjia III", Kind = "litorjia", Rank = 3 },
        new LitTemplateInfo { Id = "litorjia-4", Label = "Litorjia IV", Kind = "litorjia", Rank = 4 },
        new LitTemplateInfo { Id = "litorjia-5", Label = "Litorjia V", Kind = "litorjia", Rank = 5 },
        new LitTemplateInfo { Id = "level-1", Label = "Tsotra indrindra (1)", Kind = "level", Rank = 10 },
        new LitTemplateInfo { Id = "level-2", Label = "Mahazatra (2)", Kind = "level", Rank = 11 },
        new LitTemplateInfo { Id = "level-3", Label = "Feno kokoa (3)", Kind = "level", Rank = 12 },
        new LitTemplateInfo { Id = "level-4", Label = "Antsam-panahy", Kind = "level", Rank = 13 }
    };

    public static int DefaultCreedVersion(string? templateId) =>
        templateId?.StartsWith("litorjia-", StringComparison.Ordinal) == true ? 2 : 1;

    /// <summary>Numéral romain (I, II, III, IV, V…) pour compter les Litorjia.</summary>
    public static string Roman(int number)
    {
        if (number <= 0) return number.ToString();
        var values = new[] { 1000, 900, 500, 400, 100, 90, 50, 40, 10, 9, 5, 4, 1 };
        var symbols = new[] { "M", "CM", "D", "CD", "C", "XC", "L", "XL", "X", "IX", "V", "IV", "I" };
        var result = new System.Text.StringBuilder();
        for (var i = 0; i < values.Length; i++)
            while (number >= values[i])
            {
                result.Append(symbols[i]);
                number -= values[i];
            }
        return result.ToString();
    }

    // =========================================================
    // BRIQUES
    // =========================================================

    private sealed class Node
    {
        public string Type { get; init; } = LitNode.TypeCustom;
        public string? Title { get; init; }
        public string? Payload { get; init; }
        public List<Node>? Children { get; init; }
    }

    private static Node N(string type, string? title = null, string? payload = null,
                          params Node[] children) => new()
    {
        Type = type,
        Title = title,
        Payload = payload,
        Children = children.Length > 0 ? children.ToList() : null
    };

    private static Node Lohahevitra(string? theme) => N(
        LitNode.TypeTitle,
        string.IsNullOrWhiteSpace(theme) ? DefaultTitle : theme.Trim());

    private static Node ReadingsSection() => N(
        LitNode.TypeSection, "Vakiteny", RolePayload(LitNode.RoleReadings));

    private static Node FanazavanaSection() => N(
        LitNode.TypeSection, "Fanazavana", null, N(LitNode.TypeCustom, "Fanambarana"));

    private static string RolePayload(string role) =>
        new JsonObject { ["role"] = role }.ToJsonString();

    private static Node[] BrickFiderana() => new[]
    {
        N(LitNode.TypeHymn, "Hira", LitPayload.Hymn("FFPM", null, null)),
        N(LitNode.TypeHymn, null, LitPayload.Hymn("FFPM", 12, new[] { 1, 2, 3 })),
        N(LitNode.TypePrayer, "Vavaka fisaorana", LitPayload.Prayer("fisaorana"))
    };

    private static Node[] BrickFanambarana() => new[]
    {
        N(LitNode.TypeHymn, null, LitPayload.Hymn("SAFIF", 105, new[] { 1, 2 })),
        N(LitNode.TypePrayer, "Vavaka fianken-keloka", LitPayload.Prayer("keloka"))
    };

    private static Node[] BrickFamelanKeloka() => new[]
    {
        N(LitNode.TypeHymn, null, LitPayload.Hymn("SAFIF", 324, new[] { 1, 2 }))
    };

    private static Node[] BrickRaharaham() => new[]
    {
        N(LitNode.TypeTitle, "Famakiana ny hafatra avy amin'ny foibe"),
        N(LitNode.TypeOffering, "Rakitra"),
        N(LitNode.TypeCustom, "Tenin'Andriamanitra · Sekoly alahady 5 mn"),
        N(LitNode.TypeHymn, null, LitPayload.Hymn("SAFIF", 326, new[] { 1, 2 }))
    };

    private static Node[] BrickFangatahana() => new[]
    {
        N(LitNode.TypeHymn, null, LitPayload.Hymn("FFPM", null, null)),
        N(LitNode.TypePrayer, "Vavaka fangatahana", LitPayload.Prayer("fangatahana")),
        N(LitNode.TypeCustom, "Asa vavolombelona"),
        N(LitNode.TypeCustom, "Harona mamangy · Lavanti-kira SAFIF")
    };

    // =========================================================
    // ARBRES
    // =========================================================

    public static string? Tree(string? templateId, string? theme = null)
    {
        var nodes = templateId switch
        {
            "level-1" => new[]
            {
                Lohahevitra(theme),
                N(LitNode.TypeSection, "Fitarihana"),
                N(LitNode.TypePrayer, "Vavaka", LitPayload.Prayer("fiderana")),
                ReadingsSection(),
                N(LitNode.TypePrayer, "Vavaka hira", LitPayload.Prayer("hira"))
            },
            "level-2" => new[]
            {
                Lohahevitra(theme),
                N(LitNode.TypeSection, "Fitarihana"),
                N(LitNode.TypeHymn, "Hira", LitPayload.Hymn("FFPM", null, null)),
                N(LitNode.TypePrayer, "Vavaka", LitPayload.Prayer("fiderana")),
                ReadingsSection(),
                FanazavanaSection(),
                N(LitNode.TypePrayer, "Vavaka hira", LitPayload.Prayer("hira"))
            },
            "level-3" => new[]
            {
                Lohahevitra(theme),
                N(LitNode.TypeSection, "Fitarihana"),
                N(LitNode.TypeHymn, "Hira", LitPayload.Hymn("FFPM", null, null)),
                N(LitNode.TypePrayer, "Vavaka", LitPayload.Prayer("fiderana")),
                ReadingsSection(),
                FanazavanaSection(),
                N(LitNode.TypeCreed, "Fanekem-pinoana apostolika", LitPayload.Creed(1)),
                N(LitNode.TypeOffering, "Rakitra"),
                N(LitNode.TypeTitle, "Toriteny"),
                N(LitNode.TypePrayer, "Vavaka hira", LitPayload.Prayer("hira")),
                N(LitNode.TypeTitle, "Tsodrano")
            },
            "level-4" => new[]
            {
                Lohahevitra(theme),
                N(LitNode.TypeSection, "Fitarihana"),
                N(LitNode.TypeHymn, "Hira", LitPayload.Hymn("FFPM", null, null)),
                N(LitNode.TypePrayer, "Vavaka", LitPayload.Prayer("fiderana")),
                ReadingsSection(),
                FanazavanaSection(),
                N(LitNode.TypeCreed, "Fanekem-pinoana apostolika", LitPayload.Creed(1)),
                N(LitNode.TypeSection, "Raharaham-piangonana", null,
                    N(LitNode.TypeTitle, "Famakiana ny hafatra avy amin'ny foibe"),
                    N(LitNode.TypeCustom, "Fanambarana")),
                N(LitNode.TypeOffering, "Rakitra"),
                N(LitNode.TypeTitle, "Toriteny"),
                N(LitNode.TypePrayer, "Vavaka hira", LitPayload.Prayer("hira")),
                N(LitNode.TypePrayer, "Vavaka fangatahana", LitPayload.Prayer("fangatahana")),
                N(LitNode.TypeCustom, "Asa vavolombelona"),
                N(LitNode.TypeTitle, "Tsodrano"),
                N(LitNode.TypeText, "Famaranana", LitPayload.Body(""))
            },
            "litorjia-1" => new[]
            {
                Lohahevitra(theme),
                N(LitNode.TypeSection, "Fiderana sy fisaorana an'Andriamanitra", null, BrickFiderana()),
                N(LitNode.TypeSection, "Fanambarana ny sitrapon'Andriamanitra", null, BrickFanambarana()),
                N(LitNode.TypeSection, "Famelan-keloka", null, BrickFamelanKeloka()),
                N(LitNode.TypeCreed, "Fanekem-pinoana apostolika", LitPayload.Creed(2)),
                N(LitNode.TypeSection, "Raharaham-piangonana", null, BrickRaharaham()),
                ReadingsSection(),
                N(LitNode.TypeTitle, "Toriteny"),
                N(LitNode.TypeHymn, null, LitPayload.Hymn("SAFIF", 328, new[] { 1, 2 })),
                N(LitNode.TypeSection, "Fangatahana sy asa", null, BrickFangatahana()),
                N(LitNode.TypeSection, "Asa fampaherezena", null,
                    N(LitNode.TypeHymn, null, LitPayload.Hymn("FFPM", 356, new[] { 1, 3 }))),
                N(LitNode.TypeTitle, "Tsodrano"),
                N(LitNode.TypeText, "Fanamarihana"),
                N(LitNode.TypeText, "Famaranana", LitPayload.Body("Doxa"))
            },
            "litorjia-2" => new[]
            {
                Lohahevitra(theme),
                N(LitNode.TypeSection, "Fiderana sy fisaorana an'Andriamanitra", null, BrickFiderana()),
                N(LitNode.TypeSection, "Raharaham-piangonana", null, BrickRaharaham()),
                N(LitNode.TypeCreed, "Fanekem-pinoana apostolika", LitPayload.Creed(2)),
                N(LitNode.TypeSection, "Fanambarana ny sitrapon'Andriamanitra", null, BrickFanambarana()),
                N(LitNode.TypeSection, "Famelan-keloka", null, BrickFamelanKeloka()),
                ReadingsSection(),
                N(LitNode.TypeTitle, "Toriteny"),
                N(LitNode.TypeSection, "Fangatahana sy asa", null, BrickFangatahana()),
                N(LitNode.TypeSection, "Asa fampaherezena", null,
                    N(LitNode.TypeHymn, null, LitPayload.Hymn("FFPM", 356, new[] { 1, 3 }))),
                N(LitNode.TypeTitle, "Tsodrano"),
                N(LitNode.TypeText, "Famaranana", LitPayload.Body("Doxa"))
            },
            "litorjia-3" => new[]
            {
                Lohahevitra(theme),
                N(LitNode.TypeSection, "Fiderana sy fisaorana an'Andriamanitra", null, BrickFiderana()),
                N(LitNode.TypeSection, "Fanambarana ny sitrapon'Andriamanitra", null, BrickFanambarana()),
                N(LitNode.TypeSection, "Famelan-keloka", null, BrickFamelanKeloka()),
                ReadingsSection(),
                N(LitNode.TypeCreed, "Fanekem-pinoana apostolika", LitPayload.Creed(2)),
                N(LitNode.TypeTitle, "Toriteny"),
                N(LitNode.TypeSection, "Raharaham-piangonana", null, BrickRaharaham()),
                N(LitNode.TypeHymn, null, LitPayload.Hymn("SAFIF", 328, new[] { 1, 2 })),
                N(LitNode.TypeSection, "Fangatahana sy asa", null, BrickFangatahana()),
                N(LitNode.TypeTitle, "Tsodrano"),
                N(LitNode.TypeText, "Famaranana", LitPayload.Body("Doxa"))
            },
            "litorjia-4" => new[]
            {
                Lohahevitra(theme),
                N(LitNode.TypeSection, "Fiderana sy fisaorana an'Andriamanitra", null, BrickFiderana()),
                N(LitNode.TypeSection, "Fanambarana ny sitrapon'Andriamanitra", null, BrickFanambarana()),
                N(LitNode.TypeSection, "Famelan-keloka", null, BrickFamelanKeloka()),
                N(LitNode.TypeCreed, "Fanekem-pinoana apostolika", LitPayload.Creed(2)),
                N(LitNode.TypeSection, "Raharaham-piangonana", null, BrickRaharaham()),
                ReadingsSection(),
                N(LitNode.TypeTitle, "Toriteny"),
                N(LitNode.TypeHymn, null, LitPayload.Hymn("SAFIF", 328, new[] { 1, 2 })),
                N(LitNode.TypeSection, "Fangatahana sy asa", null, BrickFangatahana()),
                N(LitNode.TypeSection, "Asa fampaherezena", null,
                    N(LitNode.TypeHymn, null, LitPayload.Hymn("FFPM", 356, new[] { 1, 3 }))),
                N(LitNode.TypeTitle, "Tsodrano"),
                N(LitNode.TypeText, "Fanamarihana"),
                N(LitNode.TypeText, "Famaranana", LitPayload.Body("Doxa"))
            },
            "litorjia-5" => new[]
            {
                Lohahevitra(theme),
                N(LitNode.TypeSection, "Fiderana sy fisaorana an'Andriamanitra", null, BrickFiderana()),
                N(LitNode.TypeSection, "Fanambarana ny sitrapon'Andriamanitra", null, BrickFanambarana()),
                N(LitNode.TypeSection, "Famelan-keloka", null, BrickFamelanKeloka()),
                N(LitNode.TypeSection, "Raharaham-piangonana", null, BrickRaharaham()),
                ReadingsSection(),
                N(LitNode.TypeCreed, "Fanekem-pinoana apostolika", LitPayload.Creed(2)),
                N(LitNode.TypeTitle, "Toriteny"),
                N(LitNode.TypeSection, "Fangatahana sy asa", null, BrickFangatahana()),
                N(LitNode.TypeSection, "Asa fampaherezena", null,
                    N(LitNode.TypeHymn, null, LitPayload.Hymn("FFPM", 356, new[] { 1, 3 }))),
                N(LitNode.TypeTitle, "Tsodrano"),
                N(LitNode.TypeText, "Famaranana", LitPayload.Body("Doxa"))
            },
            _ => null
        };

        return nodes is null ? null : Serialize(nodes);
    }

    private static string Serialize(IEnumerable<Node> nodes)
    {
        var array = new JsonArray();
        foreach (var node in nodes) array.Add(ToJson(node));
        return array.ToJsonString();
    }

    private static JsonObject ToJson(Node node)
    {
        var obj = new JsonObject { ["type"] = node.Type };
        if (!string.IsNullOrWhiteSpace(node.Title)) obj["title"] = node.Title;
        if (!string.IsNullOrWhiteSpace(node.Payload)) obj["payload"] = node.Payload;
        if (node.Children is { Count: > 0 })
        {
            var children = new JsonArray();
            foreach (var child in node.Children) children.Add(ToJson(child));
            obj["children"] = children;
        }
        return obj;
    }

    /// <summary>
    /// Remplace le titre du nœud d'en-tête d'un arbre par le lohahevitra
    /// du mois (sans réécrire la base).
    /// </summary>
    public static string? WithLohahevitra(string? treeJson, string? theme)
    {
        if (string.IsNullOrWhiteSpace(treeJson) || string.IsNullOrWhiteSpace(theme))
            return treeJson;

        try
        {
            if (JsonNode.Parse(treeJson) is not JsonArray array) return treeJson;
            foreach (var item in array)
            {
                if (item is JsonObject obj &&
                    obj["type"]?.ToString() == LitNode.TypeTitle)
                {
                    obj["title"] = theme.Trim();
                    return array.ToJsonString();
                }
            }
        }
        catch { }
        return treeJson;
    }

    /// <summary>Aperçu : premiers titres de l'arbre, séparés par « · ».</summary>
    public static string Preview(string? treeJson)
    {
        if (string.IsNullOrWhiteSpace(treeJson)) return "";
        try
        {
            if (JsonNode.Parse(treeJson) is not JsonArray array) return "";
            var titles = array
                .OfType<JsonObject>()
                .Select(o => o["title"]?.ToString()?.Trim())
                .Where(t => !string.IsNullOrWhiteSpace(t))
                .Take(6)
                .ToList();
            return string.Join(" · ", titles);
        }
        catch { return ""; }
    }
}
