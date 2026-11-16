namespace BaibolyDesktop.Models;

/// <summary>
/// Portage de com.fa.baiboly.models.Verse.
/// Le schéma réel de bible_verses (baiboly_mg.db) est :
/// id, version, version_id, language, testament,
/// book_number, book_name, chapter, verse, text, title
/// </summary>
public class Verse
{
    public long Id { get; set; }
    public int Number { get; set; }
    public string Text { get; set; } = "";
    public string? Title { get; set; }

    /// <summary>Label affiché à côté du texte (ex. "16.").</summary>
    public string NumberLabel => $"{Number}.";
}
