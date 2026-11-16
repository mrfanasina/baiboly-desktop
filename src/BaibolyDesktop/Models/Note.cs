namespace BaibolyDesktop.Models;

/// <summary>
/// Portage de com.fa.baiboly.models.Note.
/// Mêmes conventions que le mobile : refKey stable (ex. "verse:MAT:3:16"),
/// corps sérialisé en JSON (segments riches) — TBD côté desktop avec TODO.
/// </summary>
public class Note
{
    public const string TypeFree = "free";
    public const string TypeVerse = "verse";
    public const string TypeSong = "song";
    public const string TypeProgram = "program";

    public long Id { get; set; } = -1;
    public string SourceType { get; set; } = TypeFree;
    public string RefLabel { get; set; } = "";
    public string RefKey { get; set; } = "";
    public string BodyJson { get; set; } = "";
    public string PlainText { get; set; } = "";
    public string? Color { get; set; }
    public bool Pinned { get; set; }
    public long CreatedAt { get; set; }
    public long UpdatedAt { get; set; }

    public bool IsAttachable() => SourceType != TypeFree;
}
