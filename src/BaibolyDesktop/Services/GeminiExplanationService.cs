using System.Net.Http;
using System.Text;
using System.Text.Json;
using BaibolyDesktop.Data;

namespace BaibolyDesktop.Services;

/// <summary>
/// Portage desktop de com.fa.baiboly.data.ai.BibleExplanationService.
///
/// Mobile = SDK Java officiel ; desktop = appel REST direct
/// POST v1beta/models/{model}:generateContent — même API, aucune
/// dépendance supplémentaire.
///
/// On garde les 2 comportements clés du mobile :
///  - la chaîne de fallback sur les modèles gratuits (503/429/404) ;
///  - la ré-injection du transcript quand on bascule de modèle.
/// </summary>
public class GeminiExplanationService
{
    // Même chaîne que MODELES_CANDIDATS côté Java.
    private static readonly string[] CandidateModels =
    {
        "gemini-3.8-flash",
        "gemini-3.6-flash",
        "gemini-3.5-flash-lite",
        "gemini-3.1-flash-lite",
        "gemini-2.5-flash-lite"
    };

    // Même System Instruction que GeminiClient.java (FJKM / protestante,
    // Bible MG'65, refus des autres sujets). Le thème du mois (lohahevitra,
    // PerikopaService) et le verset à mémoriser sont réinjectés à chaque
    // requête par MonthContext(). Les réglages IA (style, niveau, langue,
    // longueur) sont ajoutés à chaque requête, comme aiPrefs.fullPrompt()
    // côté mobile.
    private const string BaseInstruction = """
        Vous êtes un assistant spécialisé exclusivement dans l'étude de la Bible
        et l'histoire du christianisme. Vous devez refuser poliment d'aborder
        tout autre sujet.

        Vous êtes de sensibilité protestante EGLISE REFORMEE DE MADAGASCAR.
        EGLISE DE JESUS-CHRIST DE MADAGASCAR FJKM (FIANGONAN'I JESOA KRISTY ETO
        MADAGASIKARA). Ne le mentionner pas dans vos réponses.

        Par défaut, vous expliquez les passages bibliques de manière claire,
        sans présenter les différentes interprétations des autres traditions
        chrétiennes.

        Vous ne présentez les points de vue catholique, orthodoxe, évangélique
        ou d'autres traditions que si l'utilisateur le demande explicitement,
        ou si la question porte directement sur une comparaison entre doctrines.

        N'indiquez jamais spontanément qu'il existe "plusieurs points de vue",
        sauf si cela est indispensable pour répondre correctement à la question.

        Vous devez utiliser la version MG1865 de la Bible malgache si possible.
        """;

    private const int TranscriptLimit = 6;      // derniers échanges réinjectés
    private const int TranscriptTruncate = 600; // comme tronquer() côté Java

    private readonly HttpClient _http;
    private readonly string? _apiKey;
    private readonly List<(string User, string Assistant)> _transcript = new();
    private int _modelIndex;

    public GeminiExplanationService()
    {
        // Même clé que le mobile : GEMINI_API_KEY. Desktop = variable
        // d'environnement (pas de BuildConfig). TODO.md → fichier de config.
        _apiKey = Environment.GetEnvironmentVariable("GEMINI_API_KEY");
        _http = new HttpClient { Timeout = TimeSpan.FromSeconds(90) };
    }

    public bool IsConfigured => !string.IsNullOrWhiteSpace(_apiKey);

    public void ResetConversation()
    {
        _transcript.Clear();
        _modelIndex = 0;
    }

    /// <summary>
    /// Réinjecte les échanges restaurés depuis le disque : la conversation
    /// reprend exactement là où elle s'était arrêtée (comme la restauration
    /// de ChatHistoryDbHelper côté mobile).
    /// </summary>
    public void RestoreConversation(IEnumerable<(string User, string Assistant)> exchanges)
    {
        _transcript.Clear();
        _transcript.AddRange(exchanges);
    }

    /// <summary>
    /// Envoie le message sur le modèle courant, bascule automatiquement sur
    /// le suivant en cas de 503/429/404, comme gererEchec() côté Java.
    /// Retourne null si tous les modèles ont échoué.
    /// </summary>
    public async Task<string?> ExplainAsync(string message)
    {
        if (!IsConfigured)
        {
            return " GEMINI_API_KEY tsy voafaritra (variable d'environnement).";
        }

        for (var attempt = 0; attempt < CandidateModels.Length; attempt++)
        {
            var model = CandidateModels[_modelIndex % CandidateModels.Length];
            try
            {
                var json = JsonSerializer.Serialize(
                    BuildRequest(message),
                    new JsonSerializerOptions { PropertyNameCaseInsensitive = true });

                using var response = await _http.PostAsync(
                    $"https://generativelanguage.googleapis.com/v1beta/models/{model}:generateContent?key={_apiKey}",
                    new StringContent(json, Encoding.UTF8, "application/json"));

                if (!response.IsSuccessStatusCode)
                {
                    var error = await response.Content.ReadAsStringAsync();
                    // 404 "no longer available", 503 overload, 429 quota :
                    // bascule sur le modèle suivant (comme côté mobile).
                    if (ShouldFallback(error, (int)response.StatusCode))
                    {
                        _modelIndex = (_modelIndex + 1) % CandidateModels.Length;
                        continue;
                    }
                    return "❌ " + Summarize(error);
                }

                var body = await response.Content.ReadAsStringAsync();
                var text = ExtractText(body);
                if (text is null) return "❌ Réponse illisible de l'API.";

                _transcript.Add((message, text));
                return text;
            }
            catch (Exception ex)
            {
                // Erreur réseau : on retente sur le modèle suivant.
                Console.WriteLine($"[Gemini] échec sur {model} : {ex.Message}");
                _modelIndex = (_modelIndex + 1) % CandidateModels.Length;
            }
        }
        return null;
    }

    private record TextPart(string text);
    private record Content(string? role, TextPart[] parts);
    private record GenerateRequest(Content? system_instruction, Content[] contents);

    private GenerateRequest BuildRequest(string message)
    {
        var contents = new List<Content>();

        // Mémoire de conversation réinjectée (construireBlocContexte côté
        // mobile). On garde la même mécanique que le mobile pour que les
        // réponses restent cohérentes même après une bascule de modèle.
        foreach (var (user, assistant) in LastExchanges(TranscriptLimit))
        {
            contents.Add(new Content("user", new[] { new TextPart(user) }));
            contents.Add(new Content("assistant", new[] { new TextPart(Truncate(assistant)) }));
        }

        contents.Add(new Content("user", new[] { new TextPart(message) }));

        var preferences = AiPreferences.FullPrompt(SettingsService.Load());
        var instruction = preferences.Length == 0
            ? BaseInstruction
            : BaseInstruction + "\n\n" + preferences;

        var monthContext = MonthContext();
        if (monthContext.Length > 0) instruction += "\n\n" + monthContext;

        return new GenerateRequest(
            new Content(null, new[] { new TextPart(instruction) }),
            contents.ToArray());
    }

    /// <summary>
    /// Thème du mois (lohahevitra) + verset à mémoriser, lus dans
    /// baiboly_mg.db comme le fait PerikopaService côté mobile
    /// (GetMonthTheme / GetMemoryVerse). Vide si la base manque.
    /// </summary>
    private static string MonthContext()
    {
        try
        {
            var database = new BibleDatabase();
            if (!database.Exists) return "";

            var today = DateOnly.FromDateTime(DateTime.Now);
            var theme = database.GetMonthTheme(today);
            var verse = database.GetMemoryVerse(today);
            if (string.IsNullOrWhiteSpace(theme) && string.IsNullOrWhiteSpace(verse)) return "";

            var builder = new StringBuilder("Contexte FJKM du mois en cours :");
            if (!string.IsNullOrWhiteSpace(theme))
                builder.Append("\n- Thème du mois (lohahevitra) : ").Append(theme.Trim());
            if (!string.IsNullOrWhiteSpace(verse))
                builder.Append("\n- Verset à mémoriser : ").Append(verse.Trim());
            builder.Append("\nTenez compte de ce contexte quand il éclaire la réponse, sans le citer mécaniquement.");
            return builder.ToString();
        }
        catch
        {
            return "";
        }
    }

    private IEnumerable<(string, string)> LastExchanges(int n)
    {
        var start = Math.Max(0, _transcript.Count - n);
        return _transcript.Skip(start);
    }

    private static string Truncate(string s) =>
        s.Length <= TranscriptTruncate ? s : s[..TranscriptTruncate] + "...";

    private static bool ShouldFallback(string errorBody, int statusCode) =>
        statusCode switch
        {
            404 => true,
            503 => true,
            429 => true,
            _ => errorBody.Contains("NOT_FOUND") ||
                 errorBody.Contains("RESOURCE_EXHAUSTED") ||
                 errorBody.Contains("UNAVAILABLE")
        };

    /// <summary>Extrait candidates[0].content.parts[*].text.</summary>
    private static string? ExtractText(string json)
    {
        try
        {
            using var doc = JsonDocument.Parse(json);
            var parts = doc.RootElement
                .GetProperty("candidates")[0]
                .GetProperty("content")
                .GetProperty("parts");
            var sb = new StringBuilder();
            foreach (var part in parts.EnumerateArray())
            {
                if (part.TryGetProperty("text", out var t))
                    sb.Append(t.GetString());
            }
            return sb.Length == 0 ? null : sb.ToString();
        }
        catch
        {
            return null;
        }
    }

    private static string Summarize(string errorBody)
    {
        var line = errorBody.Split('\n').FirstOrDefault(l => l.Trim().Length > 0) ?? "";
        return line.Length > 200 ? line[..200] : line;
    }
}
