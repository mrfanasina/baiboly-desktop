using System.Collections.Generic;
using System.Text;

namespace BaibolyDesktop.Services;

/// <summary>Une option proposée par les réglages IA (valeur stable + libellé).</summary>
public sealed class AiOption
{
    public string Value { get; init; } = "";
    public string Label { get; init; } = "";
    public string Description { get; init; } = "";
}

/// <summary>
/// Portage de com.fa.baiboly.data.ai.AiPreferencesService.
/// Les quatre choix (style, niveau, langue, longueur) sont stockés dans
/// settings.json et convertis en consignes injectées dans le prompt
/// système de Gemini, comme côté mobile.
/// </summary>
public static class AiPreferences
{
    // Style
    public const string StyleDefault = "default";
    public const string StyleHistory = "history";
    public const string StyleChildren = "children";
    public const string StyleDeep = "deep";
    public const string StyleSummary = "summary";

    // Niveau
    public const string LevelBeginner = "beginner";
    public const string LevelIntermediate = "intermediate";
    public const string LevelAdvanced = "advanced";

    // Langue
    public const string LangMalagasy = "mg";
    public const string LangFrench = "fr";
    public const string LangAuto = "auto";

    // Longueur
    public const string LengthShort = "short";
    public const string LengthStandard = "standard";
    public const string LengthDetailed = "detailed";

    public static readonly AiOption[] Styles =
    {
        new() { Value = StyleDefault, Label = "Tsotra", Description = "Fanazavana mazava sy tsotra" },
        new() { Value = StyleHistory, Label = "Tantara fahiny", Description = "Contexte historique et culturel" },
        new() { Value = StyleChildren, Label = "Ho an'ny ankizy", Description = "Mots simples et images concrètes" },
        new() { Value = StyleDeep, Label = "Lalina", Description = "Exégèse et théologie développée" },
        new() { Value = StyleSummary, Label = "Famintinana", Description = "Idée principale et points clés" }
    };

    public static readonly AiOption[] Levels =
    {
        new() { Value = LevelBeginner, Label = "Vaovao", Description = "Découvre la Bible" },
        new() { Value = LevelIntermediate, Label = "Antonony", Description = "Ni trop simple ni trop savant" },
        new() { Value = LevelAdvanced, Label = "Theolojika", Description = "Catéchiste ou étudiant" }
    };

    public static readonly AiOption[] Languages =
    {
        new() { Value = LangMalagasy, Label = "Malagasy", Description = "Réponses en malgache" },
        new() { Value = LangFrench, Label = "Français", Description = "Réponses en français" },
        new() { Value = LangAuto, Label = "Auto", Description = "Langue du texte envoyé" }
    };

    public static readonly AiOption[] Lengths =
    {
        new() { Value = LengthShort, Label = "Fohy", Description = "Quelques phrases" },
        new() { Value = LengthStandard, Label = "Antonony", Description = "Réponse équilibrée" },
        new() { Value = LengthDetailed, Label = "Antsipiriany", Description = "Réponse structurée et complète" }
    };

    public static string StylePrompt(string? value) => value switch
    {
        StyleHistory =>
            "Adopte un ton d'enseignement sur l'histoire ancienne : explique le contexte " +
            "historique et culturel de l'époque du passage (peuples, coutumes, langues, " +
            "géographie), l'arrière-plan historique du texte et les événements de l'époque " +
            "qui éclairent sa signification.",
        StyleChildren =>
            "Explique comme à des enfants de 6 à 10 ans : utilise des mots très simples, " +
            "des images concrètes et une petite histoire pour illustrer. Termine par une " +
            "leçon facile à retenir. Évite les termes théologiques.",
        StyleDeep =>
            "Va en profondeur : analyse exégétique (texte original, grec/hébreu quand " +
            "pertinent), contexte littéraire, structure du passage, théologie développée, " +
            "et liens avec l'ensemble de la Bible. Niveau étudiant en théologie.",
        StyleSummary =>
            "Fais un résumé : l'idée principale du passage en une phrase, puis 2 ou 3 " +
            "points clés maximum, puis une application pratique courte. Sois très concis.",
        _ =>
            "Explique le passage de manière claire et accessible, avec le contexte utile " +
            "et une application pratique."
    };

    public static string LevelPrompt(string? value) => value switch
    {
        LevelBeginner =>
            "Public : personne qui découvre la Bible. Vocabulaire simple, explique les " +
            "mots chrétiens (grâce, alliance, sainteté...) et les références bibliques " +
            "auxquelles tu fais allusion.",
        LevelAdvanced =>
            "Public : catéchiste, prédicateur ou étudiant en théologie. Tu peux utiliser " +
            "un vocabulaire théologique précis et des références croisées détaillées.",
        _ => ""
    };

    public static string LanguagePrompt(string? value) => value switch
    {
        LangFrench => "Réponds en français.",
        LangAuto => "Réponds dans la langue du texte fourni par l'utilisateur.",
        _ =>
            "Réponds en malgache (utilisant le vocabulaire biblique de la version MG1865 " +
            "quand tu cites la Bible)."
    };

    public static string LengthPrompt(string? value) => value switch
    {
        LengthShort => "Réponds brièvement : quelques phrases seulement.",
        LengthDetailed =>
            "Réponds de façon détaillée et structurée : plusieurs paragraphes avec des " +
            "sous-titres si utile.",
        _ => ""
    };

    /// <summary>Bloc complet de personnalisation (lignes vides omises).</summary>
    public static string FullPrompt(AppSettings settings)
    {
        var builder = new StringBuilder();
        void Append(string line)
        {
            if (string.IsNullOrWhiteSpace(line)) return;
            if (builder.Length > 0) builder.Append('\n');
            builder.Append(line.Trim());
        }

        Append(StylePrompt(settings.AiStyle));
        Append(LevelPrompt(settings.AiLevel));
        Append(LanguagePrompt(settings.AiLanguage));
        Append(LengthPrompt(settings.AiLength));
        return builder.ToString().Trim();
    }
}
