namespace BaibolyDesktop.Models;

/// <summary>Fiche du dictionnaire biblique (table bible_dictionary).</summary>
public class DictionaryEntry
{
    public int Id { get; set; }
    public string Headword { get; set; } = "";
    public string HeadwordNorm { get; set; } = "";
    public string? Qualifier { get; set; }
    public string Definition { get; set; } = "";

    public string DisplayHeadword => string.IsNullOrWhiteSpace(Qualifier)
        ? Headword
        : $"{Headword} ({Qualifier})";

    public string Initial => string.IsNullOrWhiteSpace(Headword)
        ? "?"
        : Headword.Trim()[..1].ToUpperInvariant();

    public string Preview
    {
        get
        {
            var flat = string.Join(" ", Definition.Split(
                new[] { ' ', '\r', '\n', '\t' },
                StringSplitOptions.RemoveEmptyEntries));
            return flat.Length > 130 ? flat[..130].TrimEnd() + "…" : flat;
        }
    }
}

/// <summary>Verset où une fiche du dictionnaire apparaît.</summary>
public class DictionaryOccurrence
{
    public int BookNumber { get; set; }
    public string Book { get; set; } = "";
    public int Chapter { get; set; }
    public int Verse { get; set; }

    public string Reference => $"{Book} {Chapter}:{Verse}";
}
