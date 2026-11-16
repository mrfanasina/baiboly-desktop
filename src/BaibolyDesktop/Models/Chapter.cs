namespace BaibolyDesktop.Models;

/// <summary>Portage de com.fa.baiboly.models.Chapter.</summary>
public class Chapter
{
    public int BookId { get; set; }
    public int Number { get; set; }
    public int VerseCount { get; set; }

    public override string ToString() => $"Toko {Number}";
}
