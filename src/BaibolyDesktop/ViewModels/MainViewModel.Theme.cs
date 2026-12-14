using System;
using System.Linq;
using BaibolyDesktop.Data;
using BaibolyDesktop.Services;
using CommunityToolkit.Mvvm.ComponentModel;

namespace BaibolyDesktop.ViewModels;

/// <summary>Un thème proposé dans les réglages (clair / sombre).</summary>
public sealed record ThemeOption(string Label, string Description, string Value);

/// <summary>
/// Bloc « Endrika » (apparence) et « Momba ny rindranasa » (à propos) des
/// réglages : équivalent desktop du mode nuit et de l'écran « À propos » du
/// mobile. Le thème est enregistré dans settings.json et appliqué à chaud.
/// </summary>
public partial class MainViewModel
{
    public ThemeOption[] ThemeOptions { get; } =
    {
        new("Mazava", "Ny endrika mahazatra (fotsy sy maitso).",
            AppSettings.ThemeLight),
        new("Maizina", "Endrika maizina ho an'ny famakiana amin'ny alina.",
            AppSettings.ThemeDark)
    };

    [ObservableProperty] private ThemeOption? _selectedTheme;

    partial void OnSelectedThemeChanged(ThemeOption? value)
    {
        if (value is null) return;

        Settings.Theme = value.Value;
        ApplyTheme(value.Value);

        // L'initialisation du view model ne doit pas réécrire le fichier.
        if (_settingsReady) SettingsService.Save(Settings);
    }

    /// <summary>Applique le thème sans redémarrer l'application.</summary>
    private static void ApplyTheme(string theme)
    {
        if (Avalonia.Application.Current is not { } app) return;
        app.RequestedThemeVariant = theme == AppSettings.ThemeDark
            ? Avalonia.Styling.ThemeVariant.Dark
            : Avalonia.Styling.ThemeVariant.Light;
    }

    // =====================================================
    // PAGE « À PROPOS »
    // =====================================================

    /// <summary>Version de l'application (csproj → assembly).</summary>
    public string AppVersion =>
        typeof(MainViewModel).Assembly.GetName().Version is { } version
            ? $"{version.Major}.{version.Minor}.{version.Build}"
            : "1.0";

    /// <summary>Bibliothèques utilisées, pour le diagnostic.</summary>
    public string RuntimeInfo => $".NET {Environment.Version} · Avalonia 11 · SQLite";

    /// <summary>Fichier SQLite lu par l'application.</summary>
    public string DataLocation => BibleDatabase.DefaultPath;

    /// <summary>Résumé du contenu chargé (livres) ou de l'absence de base.</summary>
    public string DatabaseSummary => DatabaseExists
        ? $"{Books.Count} boky voaloady · {Verses.Count} andininy farany"
        : "Tsy hita ny rakitra baiboly_mg.db";

    /// <summary>
    /// Recalcule la page À propos : la base n'est chargée qu'après le
    /// démarrage, donc le résumé est rafraîchi à chaque ouverture.
    /// </summary>
    private void RefreshAbout()
    {
        OnPropertyChanged(nameof(AppVersion));
        OnPropertyChanged(nameof(RuntimeInfo));
        OnPropertyChanged(nameof(DataLocation));
        OnPropertyChanged(nameof(DatabaseSummary));
    }
}
