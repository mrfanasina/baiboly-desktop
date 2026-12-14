using Avalonia.Media;
using BaibolyDesktop.Data;

namespace BaibolyDesktop.Models;

/// <summary>
/// Portage de com.fa.baiboly.models.Note.
/// Mêmes conventions que le mobile : refKey stable (ex. "verse:MAT:3:16"),
/// corps sérialisé par RichTextCodec (même JSON que RichTextCodec.java).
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

    // Champs d'affichage (non enregistrés), comme les champs transient du mobile.
    public string DisplayTitle { get; set; } = "";
    public string DisplaySnippet { get; set; } = "";
    public string DateLabel { get; set; } = "";

    public bool IsAttachable() => SourceType != TypeFree;
    public bool HasRef => !string.IsNullOrWhiteSpace(RefLabel);
    public bool HasSnippet => !string.IsNullOrWhiteSpace(DisplaySnippet);
    public string ColorBar => string.IsNullOrWhiteSpace(Color) ? "#9E9E9E" : Color!;

    /// <summary>Bandeau de la carte, prêt à lier à un Background Avalonia.</summary>
    public IBrush ColorBrush
    {
        get
        {
            try { return new SolidColorBrush(Avalonia.Media.Color.Parse(ColorBar)); }
            catch { return new SolidColorBrush(Avalonia.Media.Color.Parse("#9E9E9E")); }
        }
    }

    /// <summary>Titre + extrait + date, recalculés après chaque lecture.</summary>
    public void RefreshDisplay()
    {
        var (title, snippet) = RichTextCodec.TitleAndSnippet(BodyJson, IsAttachable());
        DisplayTitle = string.IsNullOrWhiteSpace(title) ? "Fanamarihana" : title;
        DisplaySnippet = snippet;
        DateLabel = UpdatedAt > 0
            ? DateTimeOffset.FromUnixTimeMilliseconds(UpdatedAt).ToLocalTime()
                .ToString("dd MMM HH:mm")
            : "";
    }

    /// <summary>Note neuve, prête à éditer (équivalent NoteService.draft).</summary>
    public static Note Draft(string sourceType, string refLabel, string refKey, string? quote)
    {
        var note = new Note
        {
            SourceType = string.IsNullOrEmpty(sourceType) ? TypeFree : sourceType,
            RefLabel = refLabel ?? "",
            RefKey = refKey ?? ""
        };
        if (!string.IsNullOrWhiteSpace(quote))
            note.BodyJson = RichTextCodec.EncodeQuotedStart(quote);
        note.RefreshDisplay();
        return note;
    }
}
