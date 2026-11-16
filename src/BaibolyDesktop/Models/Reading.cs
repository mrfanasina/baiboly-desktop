namespace BaibolyDesktop.Models;

/// <summary>
/// Portage de com.fa.baiboly.models.PerikopaDay : les lectures
/// liturgiques d'un jour (références "Sal 111:1-10", "Jao 1:1-5", …).
/// </summary>
public class PerikopaDay
{
    public string Date { get; set; } = "";
    public string Name { get; set; } = "";
    public string Season { get; set; } = "";
    public List<string> Readings { get; set; } = new();
}

/// <summary>Résultat de recherche FTS avec sa référence biblique affichable.</summary>
public class SearchResult
{
    public int BookId { get; set; }
    public string Book { get; set; } = "";
    public int Chapter { get; set; }
    public int Number { get; set; }
    public string Text { get; set; } = "";

    public string Reference => $"{Book} {Chapter}:{Number}";
}

/// <summary>Une référence biblique résolue (ex. "Gen 2:4-9") en versets.</summary>
public class ResolvedReading
{
    public string Reference { get; set; } = "";
    public int BookId { get; set; }
    public int Chapter { get; set; }
    public List<Verse> Verses { get; set; } = new();
}
