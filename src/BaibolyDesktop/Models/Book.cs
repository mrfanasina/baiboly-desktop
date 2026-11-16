using Avalonia.Media;
using Avalonia.Media.Immutable;

namespace BaibolyDesktop.Models;

/// <summary>
/// Portage de com.fa.baiboly.models.Book.
/// "id" = numero canonique du livre (bible_books.numero).
/// Même base (baiboly_mg.db), même numérotation ⇒ les références
/// échangées avec le mobile restent identiques.
/// </summary>
public class Book
{
    public int Id { get; set; }
    public string ShortName { get; set; } = "";
    public string LongName { get; set; } = "";
    public string Color { get; set; } = "";

    /// <summary>Les 39 premiers livres forment l'Ancien Testament.</summary>
    public bool IsOldTestament => Id <= 39;

    /// <summary>
    /// Couleur de section (bible_sections.color) appliquée en fond très
    /// transparent, comme le mobile (Color.argb(30, r, g, b)).
    /// </summary>
    public IBrush TintBrush
    {
        get
        {
            try
            {
                if (!string.IsNullOrWhiteSpace(Color))
                {
                    var color = Avalonia.Media.Color.Parse(Color.Trim());
                    return new ImmutableSolidColorBrush(color, 0.12);
                }
            }
            catch
            {
                // Couleur absente ou invalide : carte neutre.
            }
            return new ImmutableSolidColorBrush(Avalonia.Media.Color.Parse("#9CA3AF"), 0.10);
        }
    }

    public override string ToString() => ShortName;
}
