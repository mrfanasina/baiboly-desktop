namespace BaibolyDesktop.Models;

/// <summary>Portage simplifié de com.fa.baiboly.models.ChatMessage (discussion IA).</summary>
public class ChatMessage
{
    /// <summary>"user" ou "assistant" — mêmes rôles que côté mobile.</summary>
    public string Role { get; set; } = "user";
    public string Text { get; set; } = "";
    public long Timestamp { get; set; }

    public bool IsUser => Role == "user";
    public bool IsAssistant => Role == "assistant";

    /// <summary>Heure locale courte, affichée sous la bulle.</summary>
    public string TimeLabel => Timestamp <= 0
        ? ""
        : DateTimeOffset.FromUnixTimeMilliseconds(Timestamp).ToLocalTime().ToString("HH:mm");
}
