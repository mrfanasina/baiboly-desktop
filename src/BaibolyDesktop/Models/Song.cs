namespace BaibolyDesktop.Models;

/// <summary>Portage de com.fa.baiboly.models.Song (ilhira)</summary>
public class Song
{
    /// <summary>Clé stable (ex. "ffpm_49"), identique côté mobile.</summary>
    public string Id { get; set; } = "";
    public int Number { get; set; }
    public string Category { get; set; } = "";
    public string Title { get; set; } = "";
    public string FirstVerse { get; set; } = "";

    /// <summary>
    /// Les hira FFPM n'ont pas de lohateny en base (814/827) : on retombe
    /// sur le début du premier couplet, comme l'aperçu du mobile.
    /// </summary>
    public string DisplayTitle => string.IsNullOrWhiteSpace(Title) ? FirstVerse : Title;
}
