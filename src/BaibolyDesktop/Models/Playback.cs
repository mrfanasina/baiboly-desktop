namespace BaibolyDesktop.Models;

/// <summary>
/// Version audio d'un hira (table playbacks). Un chant peut avoir
/// plusieurs versions, distinguées par Label.
/// </summary>
public class Playback
{
    public const string SourceLocal = "local";
    public const string SourceServer = "server";
    public const string SourceFolder = "folder";

    public long Id { get; set; }
    public string Category { get; set; } = "";
    public int Number { get; set; }
    public string Title { get; set; } = "";
    public string FilePath { get; set; } = "";
    public string Source { get; set; } = SourceLocal;
    public long CreatedAt { get; set; }
    public string? Label { get; set; }
    public string? DocUri { get; set; }

    public string DisplayLabel(int index)
    {
        if (!string.IsNullOrWhiteSpace(Label)) return Label!;
        if (Source == SourceServer) return "Serveur";
        if (!string.IsNullOrWhiteSpace(Title)) return Title;
        return "Version " + (index + 1);
    }

    /// <summary>Libellé affiché dans la liste des versions.</summary>
    public string DisplayLabelText => DisplayLabel(0);

    public string SourceLabel => Source switch
    {
        SourceServer => "Serveur",
        SourceFolder => "Dossier",
        _ => "Local"
    };

    /// <summary>URL du MP3 sur le serveur (règle PlaybackApi du mobile).</summary>
    public static string BuildUrl(string category, int number)
    {
        var cat = (category ?? "").Trim().ToLowerInvariant();
        string folder;
        string laharana;
        if (cat is "ff" or "antema")
        {
            folder = cat == "ff" ? "ffanampiny" : "antema";
            laharana = number.ToString("00");
        }
        else
        {
            folder = cat;
            laharana = number.ToString("000");
        }
        return "https://www.fifohazana-fpma.org/images/"
               + Uri.EscapeDataString(folder) + "/" + laharana + ".mp3";
    }
}
