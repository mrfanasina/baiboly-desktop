namespace BaibolyDesktop.Models;

/// <summary>Portage de com.fa.baiboly.models.History (table history).</summary>
public class History
{
    public long Id { get; set; }
    public string Reading { get; set; } = "";
    public long Timestamp { get; set; }
    public string Type { get; set; } = "";
}
