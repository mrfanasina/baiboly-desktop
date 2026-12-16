namespace BaibolyDesktop.Models;

/// <summary>
/// Une diapositive de projection : le texte affiché sur l'écran 2, avec des
/// réglages propres (taille, police, couleur, fond, gras). Un réglage null
/// signifie « hérite du style global » ; une chaîne vide signifie « aucun »
/// (par exemple pour retirer une image de fond sur une seule diapositive).
/// </summary>
public class ProjectionSlide
{
    public const string KindVerse = "verse";
    public const string KindSong = "song";
    public const string KindCreed = "creed";
    public const string KindText = "text";
    public const string KindTitle = "title";
    public const string KindReadingTitle = "reading-title";
    public const string KindSongTitle = "song-title";

    public string Kind { get; set; } = KindVerse;

    /// <summary>Numéro de la diapositive dans le deck (1-based), posé au chargement.</summary>
    public int Number { get; set; }

    /// <summary>Référence affichée en haut (ex. « Gen 1:16 », « FFPM 49 »).</summary>
    public string Reference { get; set; } = "";

    /// <summary>Sous-titre affiché sous la référence (« Andininy 2 », titre…).</summary>
    public string Title { get; set; } = "";

    public string Text { get; set; } = "";

    // Réglages propres à cette diapositive (null = réglage global).
    public double? FontSize { get; set; }
    public string? FontFamily { get; set; }
    public string? TextColor { get; set; }
    public string? BackgroundColor { get; set; }
    public string? BackgroundImage { get; set; }
    public bool? Bold { get; set; }

    /// <summary>Animation d'entrée propre à cette diapositive (null = réglage global).</summary>
    public string? Transition { get; set; }

    /// <summary>Déjà découpée en lignes prêtes (4 lignes max, gros corps) :
    /// la projection ne la redécoupe pas.</summary>
    public bool Paginated { get; set; }

    public bool HasOverrides =>
        FontSize is not null || FontFamily is not null || TextColor is not null ||
        BackgroundColor is not null || BackgroundImage is not null || Bold is not null ||
        Transition is not null;

    /// <summary>Diapositive de titre : pas de bandeau de référence, un grand titre
    /// (section, passage biblique ou chant).</summary>
    public bool IsTitleOnly =>
        Kind is KindTitle or KindReadingTitle or KindSongTitle;

    public void ClearOverrides()
    {
        FontSize = null;
        FontFamily = null;
        TextColor = null;
        BackgroundColor = null;
        BackgroundImage = null;
        Bold = null;
        Transition = null;
    }
}

/// <summary>Petites aides couleur partagées par la projection et le PowerPoint.</summary>
public static class ProjectionColor
{
    /// <summary>Vrai si la couleur est claire (texte à poser sur fond sombre).</summary>
    public static bool IsLight(string? value)
    {
        var raw = (value ?? "").Trim().TrimStart('#');
        if (raw.Length == 8) raw = raw[2..];
        if (raw.Length != 6) return false;
        try
        {
            var r = Convert.ToInt32(raw[..2], 16);
            var g = Convert.ToInt32(raw.Substring(2, 2), 16);
            var b = Convert.ToInt32(raw.Substring(4, 2), 16);
            return (0.299 * r + 0.587 * g + 0.114 * b) / 255 > 0.62;
        }
        catch
        {
            return false;
        }
    }
}

/// <summary>
/// Style global de la projection (persisté dans settings.json). Chaque
/// diapositive peut surcharger ces valeurs, mais c'est ce style qui sert de
/// référence à la fenêtre de projection et au PowerPoint généré.
/// </summary>
public class ProjectionStyle
{
    public string FontFamily { get; set; } = "Georgia";
    public double FontSize { get; set; } = 60;
    public string TextColor { get; set; } = "#1F1F1F";
    public string BackgroundColor { get; set; } = "#FFFFFF";

    /// <summary>Fichier du dossier images/, ou vide pour un fond uni.</summary>
    public string BackgroundImage { get; set; } = "";

    public bool Bold { get; set; } = true;
    public double TitleSize { get; set; } = 120;
    public bool ShowReference { get; set; } = true;

    /// <summary>Animation entre deux diapositives : fade, push, wipe, circle, zoom, none.</summary>
    public string Transition { get; set; } = "fade";

    /// <summary>Dans PowerPoint, le texte apparaît en fondu au clic.</summary>
    public bool AnimateText { get; set; } = true;

    /// <summary>Couleur des diapositives de section (séparateurs).</summary>
    public string TitleColor { get; set; } = "#C40E5A";

    /// <summary>Opacité du voile sur l'image de fond, en pourcentage (0 = aucun voile).</summary>
    public int ImageVeil { get; set; } = 65;

    /// <summary>Insérer une diapositive séparateur avant chaque étape d'un programme.</summary>
    public bool Separators { get; set; }

    /// <summary>Lignes maximum par diapositive (0 = pas de limite) : au-delà,
    /// le texte est découpé pour ne jamais dépasser ce nombre de lignes.</summary>
    public int MaxLinesPerSlide { get; set; }

    public double EffectiveSize(ProjectionSlide? slide) => slide?.FontSize ?? FontSize;
    public string EffectiveFont(ProjectionSlide? slide) => slide?.FontFamily ?? FontFamily;
    public string EffectiveColor(ProjectionSlide? slide) => slide?.TextColor ?? TextColor;
    public string EffectiveBackground(ProjectionSlide? slide) =>
        slide?.BackgroundColor ?? BackgroundColor;
    public string EffectiveImage(ProjectionSlide? slide) =>
        slide?.BackgroundImage ?? BackgroundImage;
    public bool EffectiveBold(ProjectionSlide? slide) => slide?.Bold ?? Bold;
    public string EffectiveTransition(ProjectionSlide? slide) =>
        string.IsNullOrWhiteSpace(slide?.Transition) ? Transition : slide!.Transition!;
}
