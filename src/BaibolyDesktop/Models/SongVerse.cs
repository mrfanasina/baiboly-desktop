namespace BaibolyDesktop.Models;

/// <summary>
/// Portage de com.fa.baiboly.models.SongVerse : un couplet (ou le refrain)
/// d'un hira. andininy = 0 pour le refrain, fiverenany = true.
/// </summary>
public class SongVerse
{
    public string SongId { get; set; } = "";
    public int Number { get; set; }
    public string Text { get; set; } = "";
    public bool IsRefrain { get; set; }

    /// <summary>Libellé affiché à gauche du couplet ("1." ou "Fiv.").</summary>
    public string Label => IsRefrain ? "Fiv." : Number > 0 ? $"{Number}." : "";
}
