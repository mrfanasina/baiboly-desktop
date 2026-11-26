namespace BaibolyDesktop.Models;

/// <summary>
/// Une ligne de solfa telle qu'elle est imprimée : les tokens d'une même
/// ligne (même page, même y) sont déjà rassemblés en un texte lisible.
/// </summary>
public class SolfaLine
{
    public int Page { get; set; }
    public int Number { get; set; }

    /// <summary>"solfa", "lyric", "mark" ou "mixed" (ligne qui mêle les trois).</summary>
    public string Kind { get; set; } = "mixed";

    public string Text { get; set; } = "";

    public bool IsNotation => Kind == "solfa";
    public bool IsLyric => Kind == "lyric";
    public bool IsMark => Kind == "mark";
}

/// <summary>
/// Partition solfa d'un hira, lue dans song_solfa_meta + song_solfa.
/// </summary>
public class SolfaSheet
{
    public string SongId { get; set; } = "";
    public string? KeySig { get; set; }
    public string? TimeSig { get; set; }
    public string? Tempo { get; set; }
    public int Pages { get; set; }
    public int NoteCount { get; set; }
    public List<SolfaLine> Lines { get; set; } = new();
}
