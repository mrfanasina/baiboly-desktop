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
    public double ReaderFontSize { get; set; } = 26;
    public double FullscreenFontSize { get; set; } = 36;
    public bool ShowVerseNumbers { get; set; } = true;
    public bool OneVersePerLine { get; set; }
    public bool BibleWideMargins { get; set; }
    public bool RememberWindow { get; set; } = true;
    public double WindowWidth { get; set; } = 1220;
    public double WindowHeight { get; set; } = 820;

    // Nom du fichier dans le dossier images/ (voir MainViewModel.Background).
    public string BackgroundImage { get; set; } = "7e1045eba3c6832b4afa7dd9c9c8dc5f.jpg";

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
