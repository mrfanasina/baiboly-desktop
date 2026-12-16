namespace BaibolyDesktop.Services;

/// <summary>Une image du dossier images/, avec un nom lisible.</summary>
public sealed record BackgroundImageOption(string Label, string FileName);

/// <summary>
/// Catalogue commun des images de fond (réglages de l'accueil et fond de la
/// projection). Les fichiers sont embarqués en ressources Avalonia, comme
/// dans BackgroundImageUri / ProjectionViewModel.
/// </summary>
public static class BackgroundCatalog
{
    public static IReadOnlyList<BackgroundImageOption> All { get; } = new[]
    {
        new BackgroundImageOption("La Cène", "7e1045eba3c6832b4afa7dd9c9c8dc5f.jpg"),
        new BackgroundImageOption("Colombe", "7edd15bbdb32595212f524181ef203a6.jpg"),
        new BackgroundImageOption("Croix et louange", "9d643eafb4a959ddeb759bd700290921.jpg"),
        new BackgroundImageOption("Prière au soleil couchant", "55b3f80b77065c137e591a64c2107e63.jpg"),
        new BackgroundImageOption("Bible et fleurs", "959f50a7dda6caa020932a8ed1bc8c8a.jpg"),
        new BackgroundImageOption("Bible et plante", "4256913a0eb35c3af116d4a82e894237.jpg"),
        new BackgroundImageOption("Parchemin et croix", "5191943ef58077b89d092c8b024cb904.jpg"),
        new BackgroundImageOption("Partition dorée", "6fb0d73cf23243aef30018ee562f7535.jpg"),
        new BackgroundImageOption("Bible et lys (lecture)", "4baaff0bed14da6f5a13445814d82e4f.jpg"),
        new BackgroundImageOption("Croix au soleil levant", "c3989b5fbf1b38ce5e51f2bb67fc0f6d.jpg"),
        new BackgroundImageOption("Oiseaux dorés", "ac3f3e58ed74577f584e8b8f1d44c7a2.jpg"),
        new BackgroundImageOption("Bougie", "eca7ba0faffb1782f4c337aea6b1c8ae.jpg"),
        new BackgroundImageOption("Partition", "11c3f3129f6651b3991c79e0703f9f08.jpg"),
        new BackgroundImageOption("Bible sombre", "68b5a4e7b005eb92229bff1a1aeeaf92.jpg"),
        new BackgroundImageOption("Croix et partition (aquarelle)", "ad243eabc4f8fbb16ad48d1610064e70.jpg"),
        new BackgroundImageOption("Partition violette", "eeee1079846d39295a11c5558b770eb1.jpg")
    };

    public static BackgroundImageOption Find(string? fileName) =>
        All.FirstOrDefault(option => option.FileName == fileName) ?? All[0];
}
