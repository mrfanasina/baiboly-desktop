using Avalonia.Media;

namespace BaibolyDesktop.Models;

/// <summary>
/// Programme d'un culte (Fandaharana) : une liste ordonnée d'items.
/// Portage de com.fa.baiboly.models.Program, même table `programs`
/// (base baiboly_mg.db) que le mobile.
/// </summary>
public class WorshipProgram
{
    public long Id { get; set; }
    public string Name { get; set; } = "";
    public long CreatedAt { get; set; }

    public List<ProgramItem> Items { get; set; } = new();

    public int ItemCount => Items.Count;

    public string DateLabel => CreatedAt <= 0
        ? ""
        : DateTimeOffset.FromUnixTimeMilliseconds(CreatedAt).ToLocalTime()
            .ToString("dd/MM/yyyy");

    public string Summary => ItemCount == 0
        ? "Tsy misy votoaty"
        : $"{ItemCount} singa";

    public string Initial => string.IsNullOrWhiteSpace(Name)
        ? "?"
        : Name.Trim()[..1].ToUpperInvariant();
}

/// <summary>
/// Élément d'un programme : type (verse/song/fanekena…), référence,
/// titre, note et favori. Mêmes colonnes que `program_items`.
/// </summary>
public class ProgramItem
{
    public long Id { get; set; }
    public long ProgramId { get; set; }
    public string Type { get; set; } = "verse";
    public string Reference { get; set; } = "";
    public string Title { get; set; } = "";
    public string? Description { get; set; }
    public bool Favorite { get; set; }
    public int Position { get; set; }

    public string DisplayTitle => string.IsNullOrWhiteSpace(Title)
        ? TypeLabel
        : Title.Trim();

    public string TypeLabel => Type switch
    {
        "song" => "Hira",
        "fanekena" => "Fanekena",
        "prayer" => "Vavaka",
        "text" => "Lahatsoratra",
        "preaching" => "Toriteny",
        "study" => "Fianarana",
        "announcement" => "Fanambarana",
        "event" => "Zava-nisy",
        "image" => "Sary",
        "audio" => "Feo",
        "video" => "Sarimihetsika",
        "document" => "Antontan-taratasy",
        "link" => "Rohy",
        "other" => "Hafa",
        _ => "Vakiteny"
    };

    public string TypeColor => Type switch
    {
        "song" => "#C40E5A",
        "fanekena" => "#7B1FA2",
        "prayer" => "#0F766E",
        "text" => "#374151",
        "preaching" => "#B45309",
        "study" => "#1D4ED8",
        "announcement" => "#6D28D9",
        "event" => "#BE123C",
        "image" => "#0891B2",
        "audio" => "#7C3AED",
        "video" => "#DC2626",
        "document" => "#4D7C0F",
        "link" => "#2563EB",
        "other" => "#6B7280",
        _ => "#2E7D32"
    };

    public string Subtitle => string.IsNullOrWhiteSpace(Reference)
        ? TypeLabel
        : Reference;

    public IBrush TypeBrush
    {
        get
        {
            try { return new SolidColorBrush(Color.Parse(TypeColor)); }
            catch { return new SolidColorBrush(Color.Parse("#2E7D32")); }
        }
    }

    public bool HasDescription => !string.IsNullOrWhiteSpace(Description);
    public bool HasTitle => !string.IsNullOrWhiteSpace(Title);
}
