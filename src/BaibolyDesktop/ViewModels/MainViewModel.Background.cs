using System.Collections.Generic;
using System.Linq;
using BaibolyDesktop.Services;
using CommunityToolkit.Mvvm.ComponentModel;

namespace BaibolyDesktop.ViewModels;

/// <summary>
/// Bloc Fond d'écran : l'image est utilisée par l'accueil, le choix des
/// livres et la liste des chants. Le choix est enregistré dans settings.json.
/// Le catalogue est partagé avec la projection (Services/BackgroundCatalog).
/// </summary>
public partial class MainViewModel
{
    public IReadOnlyList<BackgroundImageOption> BackgroundOptions => BackgroundCatalog.All;

    [ObservableProperty] private BackgroundImageOption _selectedBackground = BackgroundCatalog.All[0];

    /// <summary>Chemin de ressource Avalonia de l'image choisie.</summary>
    public string BackgroundImageUri =>
        $"avares://BaibolyDesktop/images/{(SelectedBackground ?? BackgroundCatalog.All[0]).FileName}";

    partial void OnSelectedBackgroundChanged(BackgroundImageOption value)
    {
        // Une ComboBox peut vider sa sélection : on garde toujours une image.
        if (value is null)
        {
            SelectedBackground = BackgroundCatalog.All[0];
            return;
        }

        Settings.BackgroundImage = value.FileName;
        OnPropertyChanged(nameof(BackgroundImageUri));

        // L'initialisation du view model ne doit pas réécrire le fichier.
        if (_settingsReady) SettingsService.Save(Settings);
    }

    /// <summary>Retrouve l'image sauvegardée, ou revient à la première.</summary>
    private static BackgroundImageOption FindBackground(string? fileName) =>
        BackgroundCatalog.Find(fileName);
}
