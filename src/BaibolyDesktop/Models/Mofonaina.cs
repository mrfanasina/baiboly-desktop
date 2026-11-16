using BaibolyDesktop.Data;

namespace BaibolyDesktop.Models;

/// <summary>
/// Portage de com.fa.baiboly.models.MofonainaData : contenu de la
/// méditation quotidienne (Mofonaina) extrait de https://www.fjkm.mg.
/// </summary>
public class MofonainaData
{
    public string? Title { get; set; }

    /// <summary>Verset du jour ("2Pet 3:1-10"), lu dans div.soratra-masina h5.</summary>
    public BibleRefParser.ParsedRef? VerseOfDay { get; set; }

    /// <summary>Première lecture de la liturgie ("Sal 117").</summary>
    public BibleRefParser.ParsedRef? BibleReading1 { get; set; }

    public Song? Song1 { get; set; }
    public Song? Song2 { get; set; }

    /// <summary>HTML brut du bloc biblique (div.soratra-masina), comme le mobile.</summary>
    public string? BibleText { get; set; }

    public string? Reflection { get; set; }
    public string? Question { get; set; }
    public string? Date { get; set; }
    public List<ReflectionSection> Sections { get; set; } = new();
    public string? Author { get; set; }
}

/// <summary>Un jour de mofonaina déjà téléchargé, relisible sans réseau.</summary>
public class MofonainaArchiveEntry
{
    public DateOnly Date { get; init; }

    /// <summary>"13 Novambra 2026" (mêmes noms de mois que le site).</summary>
    public string Label { get; init; } = "";

    public string? Title { get; init; }
    public string FilePath { get; init; } = "";
}

/// <summary>Portage de com.fa.baiboly.models.ReflectionSection.</summary>
public class ReflectionSection
{
    public string? Title { get; set; }
    public List<string> Paragraphs { get; set; } = new();

    /// <summary>L'intro n'a pas de titre : on n'affiche pas de ligne vide.</summary>
    public bool HasTitle => !string.IsNullOrWhiteSpace(Title);
}
