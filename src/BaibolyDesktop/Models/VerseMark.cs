namespace BaibolyDesktop.Models;

/// <summary>
/// Portage de com.fa.baiboly.models.VerseMark.
/// Une marque = un surlignage coloré ('highlight') ou un favori ('favorite'),
/// identifiée par (nom court du livre, chapitre, verset, type) comme sur
/// le mobile (base baiboly_marks.db, table verse_marks).
/// </summary>
public class VerseMark
{
    public long Id { get; set; }
    public string BookShortName { get; set; } = "";
    public int Chapter { get; set; }
    public int VerseNumber { get; set; }
    public string Type { get; set; } = "";
    public string? Color { get; set; }
    public long CreatedAt { get; set; }
}

/// <summary>État combiné d'un verset (surlignage + favori), pour le rendu.</summary>
public class VerseMarkState
{
    public string? HighlightColor { get; set; }
    public bool IsFavorite { get; set; }
}
