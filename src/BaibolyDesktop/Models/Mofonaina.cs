using System.Windows.Input;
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

    /// <summary>
    /// Étapes de la liturgie, dans l'ordre du site :
    /// "Sal 24.7-10 / Hira 140: 1 / Vavaka / Mofonaina / Vavaka / Hira 643: 1,2".
    /// </summary>
    public List<string> Liturgy { get; set; } = new();

    /// <summary>HTML brut du bloc biblique (div.soratra-masina), comme le mobile.</summary>
    public string? BibleText { get; set; }

    /// <summary>Texte du bloc biblique, paragraphe par paragraphe.</summary>
    public List<string> ReadingParagraphs { get; set; } = new();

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

/// <summary>Un hira cité par le mofonaina, cliquable vers le Fihirana.</summary>
public class MofonainaSong
{
    public string Label { get; init; } = "";
    public string Category { get; init; } = "";
    public int Number { get; init; }
    public ICommand? Command { get; init; }
}

/// <summary>Une étape de la liturgie affichée dans l'aperçu du Mofonaina.</summary>
public class MofonainaStep
{
    public string Title { get; init; } = "";
    public string Subtitle { get; init; } = "";

    public bool IsReading { get; init; }
    public bool IsSong { get; init; }
    public bool IsPrayer { get; init; }
    public bool IsArticle { get; init; }

    public string TintBackground { get; init; } = "#E7EDEC";
    public string TintForeground { get; init; } = "#264653";

    /// <summary>Action au clic (seule la lecture ouvre la Baiboly).</summary>
    public ICommand? Command { get; init; }
}

/// <summary>Portage de com.fa.baiboly.models.ReflectionSection.</summary>
public class ReflectionSection
{
    public string? Title { get; set; }
    public List<string> Paragraphs { get; set; } = new();

    /// <summary>L'intro n'a pas de titre : on n'affiche pas de ligne vide.</summary>
    public bool HasTitle => !string.IsNullOrWhiteSpace(Title);
}
