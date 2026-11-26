namespace BaibolyDesktop.Models;

/// <summary>Portage de com.fa.baiboly.models.History (table history).</summary>
public class History
{
    public long Id { get; set; }
    public string Reading { get; set; } = "";
    public long Timestamp { get; set; }
    public string Type { get; set; } = "";

    public string WhenLabel => Timestamp <= 0
        ? ""
        : DateTimeOffset.FromUnixTimeMilliseconds(Timestamp)
            .ToLocalTime().ToString("dd/MM/yyyy - HH:mm");
}
