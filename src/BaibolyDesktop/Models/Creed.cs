using System.Text.RegularExpressions;

namespace BaibolyDesktop.Models;

/// <summary>
/// Portage de com.fa.baiboly.models.Fanekena + CodeAdapter :
/// un fanekem-pinoana en malgache (table creeds, language = 'mg').
/// </summary>
public class Creed
{
    private static readonly Regex CodePattern = new("^[A-Z]+\\d+$", RegexOptions.Compiled);

    public int Id { get; set; }
    public string Code { get; set; } = "";
    public string Text { get; set; } = "";

    /// <summary>"v1" -> "Fanekem-pinoana 1" (même règle que CodeAdapter).</summary>
    public string DisplayName
    {
        get
        {
            if (string.IsNullOrWhiteSpace(Code)) return "Fanekena";
            var upper = Code.ToUpperInvariant();
            return CodePattern.IsMatch(upper)
                ? "Fanekem-pinoana " + Regex.Replace(upper, "^[A-Z]+", "")
                : Code;
        }
    }

    /// <summary>Numéro seul pour la pastille ("V12" -> "12").</summary>
    public string Badge
    {
        get
        {
            var digits = new string(Code.Where(char.IsDigit).ToArray());
            if (digits.Length > 0) return digits;
            return Code.Length > 2 ? Code[..2] : Code;
        }
    }

    /// <summary>Extrait d'une ligne, 100 caractères comme sur le mobile.</summary>
    public string Preview
    {
        get
        {
            var flat = string.Join(" ", Text.Split(
                new[] { ' ', '\r', '\n', '\t' },
                StringSplitOptions.RemoveEmptyEntries));
            return flat.Length > 100 ? flat[..100].TrimEnd() + "…" : flat;
        }
    }
}
