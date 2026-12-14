namespace BaibolyDesktop.Models;

/// <summary>
/// Un jour du livret « Aina sy Fahasalamana » (mofonaina.json du mobile).
/// </summary>
public class AinaDay
{
    public string Id { get; set; } = "";
    public string DateIso { get; set; } = "";
    public int DayIndex { get; set; }
    public string DayNameMg { get; set; } = "";
    public string MonthMg { get; set; } = "";
    public int Year { get; set; }
    public string BibleReference { get; set; } = "";
    public string ThemeSlogan { get; set; } = "";
    public string Meditation { get; set; } = "";
    public string MessageToday { get; set; } = "";
    public string Prayer { get; set; } = "";
    public string Author { get; set; } = "";

    public string FormattedDate => DateOnly.TryParse(DateIso, out var date)
        ? $"{DayNameMg} {DayIndex} {MonthMg} {Year}".Trim()
        : DateIso;

    public string DayLabel => $"{DayNameMg} {DayIndex}".Trim();

    public bool HasMeditation => !string.IsNullOrWhiteSpace(Meditation);
    public bool HasMessage => !string.IsNullOrWhiteSpace(MessageToday);
    public bool HasPrayer => !string.IsNullOrWhiteSpace(Prayer);
    public bool HasReference => !string.IsNullOrWhiteSpace(BibleReference);
    public bool HasTheme => !string.IsNullOrWhiteSpace(ThemeSlogan);

    /// <summary>Référence normalisée pour le lecteur (« 1 Kor. 3:1–9 »).</summary>
    public string ReadingReference =>
        BibleReference.Replace('–', '-').Replace('—', '-')
            .Replace(".", "")
            .Replace("  ", " ")
            .Trim();
}
