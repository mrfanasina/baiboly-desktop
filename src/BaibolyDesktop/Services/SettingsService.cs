using System;
using System.IO;
using System.Text.Json;

namespace BaibolyDesktop.Services;

/// <summary>
/// Réglages de confort persistés (équivalent desktop de l'écran
/// « Réglages » du mobile) : taille du texte, affichage des numéros,
/// un verset par ligne. Un simple JSON dans le dossier utilisateur,
/// lisible et modifiable à la main.
/// </summary>
public class AppSettings
{
    public const string ThemeLight = "light";
    public const string ThemeDark = "dark";

    public double ReaderFontSize { get; set; } = 26;
    public double FullscreenFontSize { get; set; } = 36;
    public bool ShowVerseNumbers { get; set; } = true;
    public bool OneVersePerLine { get; set; }
    public bool BibleWideMargins { get; set; }
    public bool RememberWindow { get; set; } = true;

    // Personnalisation de l'assistant IA (équivalent AiPreferencesService).
    public string AiStyle { get; set; } = AiPreferences.StyleDefault;
    public string AiLevel { get; set; } = AiPreferences.LevelIntermediate;
    public string AiLanguage { get; set; } = AiPreferences.LangMalagasy;
    public string AiLength { get; set; } = AiPreferences.LengthStandard;
    public double WindowWidth { get; set; } = 1220;
    public double WindowHeight { get; set; } = 820;

    // Nom du fichier dans le dossier images/ (voir MainViewModel.Background).
    public string BackgroundImage { get; set; } = "7e1045eba3c6832b4afa7dd9c9c8dc5f.jpg";

    // Thème clair (mazava) ou sombre (maizina), équivalent du mode nuit.
    public string Theme { get; set; } = ThemeLight;

    // Style par défaut de la projection (écran 2 et PowerPoint). Chaque
    // diapositive peut ensuite surcharger ces valeurs dans l'application.
    public string ProjectionFontFamily { get; set; } = "Georgia";
    public double ProjectionFontSize { get; set; } = 60;
    public string ProjectionTextColor { get; set; } = "#1F1F1F";
    public string ProjectionBackgroundColor { get; set; } = "#FFFFFF";
    public string ProjectionBackgroundImage { get; set; } = "";
    public bool ProjectionBold { get; set; } = true;
    public double ProjectionTitleSize { get; set; } = 120;
    public bool ProjectionShowReference { get; set; } = true;

    // Animation et habillage du PowerPoint / de la projection.
    public string ProjectionTransition { get; set; } = "fade";
    public bool ProjectionAnimateText { get; set; } = true;
    public string ProjectionTitleColor { get; set; } = "#C40E5A";
    public int ProjectionImageVeil { get; set; } = 65;
    public bool ProjectionSeparators { get; set; }
    public int ProjectionMaxLines { get; set; }

    // Permet de faire évoluer les valeurs par défaut une seule fois.
    public int SettingsVersion { get; set; }
}

public static class SettingsService
{
    private static readonly string Folder = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "BaibolyDesktop");

    private static readonly string FilePath = Path.Combine(Folder, "settings.json");

    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };

    public static AppSettings Load()
    {
        try
        {
            if (!File.Exists(FilePath)) return new AppSettings();
            var json = File.ReadAllText(FilePath);
            var settings = JsonSerializer.Deserialize<AppSettings>(json) ?? new AppSettings();

            // Anciens réglages par défaut : on les agrandit un peu.
            if (settings.SettingsVersion < 1)
            {
                if (settings.ReaderFontSize == 24) settings.ReaderFontSize = 26;
                if (settings.FullscreenFontSize == 34) settings.FullscreenFontSize = 36;
                settings.SettingsVersion = 1;
            }

            // Le parchemin très clair était le fond par défaut : on passe
            // à la Cène pour que le fond soit réellement visible.
            if (settings.SettingsVersion < 2)
            {
                if (settings.BackgroundImage == "5191943ef58077b89d092c8b024cb904.jpg")
                    settings.BackgroundImage = "7e1045eba3c6832b4afa7dd9c9c8dc5f.jpg";
                settings.SettingsVersion = 2;
            }

            // Thème : une valeur inconnue revient au thème clair.
            if (settings.SettingsVersion < 3)
            {
                if (settings.Theme != AppSettings.ThemeDark)
                    settings.Theme = AppSettings.ThemeLight;
                settings.SettingsVersion = 3;
            }

            // Taille des titres : l'ancienne valeur 30 était un reliquat ;
            // la taille réelle du grand titre est 120 pt.
            if (settings.SettingsVersion < 4)
            {
                if (Math.Abs(settings.ProjectionTitleSize - 30) < 0.5)
                    settings.ProjectionTitleSize = 120;
                settings.SettingsVersion = 4;
            }

            return settings;
        }
        catch
        {
            // Un réglage illisible ne doit jamais empêcher l'app de démarrer.
            return new AppSettings();
        }
    }

    public static void Save(AppSettings settings)
    {
        try
        {
            Directory.CreateDirectory(Folder);
            File.WriteAllText(FilePath, JsonSerializer.Serialize(settings, JsonOptions));
        }
        catch
        {
            // Les réglages sont un confort : l'échec d'écriture est silencieux.
        }
    }
}
