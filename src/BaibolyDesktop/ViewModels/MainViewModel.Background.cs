using System.Collections.Generic;
using System.Linq;
using BaibolyDesktop.Services;
using CommunityToolkit.Mvvm.ComponentModel;

namespace BaibolyDesktop.ViewModels;

/// <summary>Une image proposée dans les réglages, avec un nom lisible.</summary>
public sealed record BackgroundOption(string Label, string FileName);

/// <summary>
/// Bloc Fond d'écran : l'image est utilisée par l'accueil, le choix des
/// livres et la liste des chants. Le choix est enregistré dans settings.json.
/// </summary>
public partial class MainViewModel
{
    // Images du dossier images/ qui restent lisibles derrière du texte.
    private static readonly IReadOnlyList<BackgroundOption> AllBackgrounds = new[]
    {
        new BackgroundOption("La Cène", "7e1045eba3c6832b4afa7dd9c9c8dc5f.jpg"),
        new BackgroundOption("Colombe", "7edd15bbdb32595212f524181ef203a6.jpg"),
        new BackgroundOption("Croix et louange", "9d643eafb4a959ddeb759bd700290921.jpg"),
        new BackgroundOption("Prière au soleil couchant", "55b3f80b77065c137e591a64c2107e63.jpg"),
        new BackgroundOption("Bible et fleurs", "959f50a7dda6caa020932a8ed1bc8c8a.jpg"),
        new BackgroundOption("Bible et plante", "4256913a0eb35c3af116d4a82e894237.jpg"),
        new BackgroundOption("Parchemin et croix", "5191943ef58077b89d092c8b024cb904.jpg"),
        new BackgroundOption("Croix au soleil levant", "c3989b5fbf1b38ce5e51f2bb67fc0f6d.jpg"),
        new BackgroundOption("Oiseaux dorés", "ac3f3e58ed74577f584e8b8f1d44c7a2.jpg"),
        new BackgroundOption("Bougie", "eca7ba0faffb1782f4c337aea6b1c8ae.jpg"),
        new BackgroundOption("Partition", "11c3f3129f6651b3991c79e0703f9f08.jpg"),
        new BackgroundOption("Bible sombre", "68b5a4e7b005eb92229bff1a1aeeaf92.jpg")
    };

    public IReadOnlyList<BackgroundOption> BackgroundOptions => AllBackgrounds;

    [ObservableProperty] private BackgroundOption _selectedBackground = AllBackgrounds[0];

    /// <summary>Chemin de ressource Avalonia de l'image choisie.</summary>
    public string BackgroundImageUri =>
        $"avares://BaibolyDesktop/images/{(SelectedBackground ?? AllBackgrounds[0]).FileName}";


    partial void OnSelectedBackgroundChanged(BackgroundOption value)
    {
        // Une ComboBox peut vider sa sélection : on garde toujours une image.
        if (value is null)
        {
            SelectedBackground = AllBackgrounds[0];
            return;
        }

        Settings.BackgroundImage = value.FileName;
        OnPropertyChanged(nameof(BackgroundImageUri));

        // L'initialisation du view model ne doit pas réécrire le fichier.
        if (_settingsReady) SettingsService.Save(Settings);
    }

    /// <summary>Retrouve l'image sauvegardée, ou revient au parchemin.</summary>
    private static BackgroundOption FindBackground(string? fileName) =>
        AllBackgrounds.FirstOrDefault(option => option.FileName == fileName)
        ?? AllBackgrounds[0];
}
