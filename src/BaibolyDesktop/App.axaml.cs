using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Avalonia.Styling;
using BaibolyDesktop.Services;
using BaibolyDesktop.ViewModels;
using BaibolyDesktop.Views.Shell;

namespace BaibolyDesktop;

public class App : Application
{
    public override void Initialize() => AvaloniaXamlLoader.Load(this);

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            // Thème choisi dans les réglages : appliqué avant la première
            // fenêtre pour éviter un clignotement clair → sombre.
            ApplyTheme(SettingsService.Load().Theme);

            // Un seul ProjectionViewModel est partagé par :
            //  - la fenêtre contrôle (lecture / navigation)
            //  - la fenêtre de projection (écran 2, plein écran)
            //  - le serveur WebSocket (commandes du mobile)
            // Quel que soit l'émetteur (clavier du PC ou téléphone),
            // c'est ce ViewModel qui pilote l'affichage projeté.
            var settings = SettingsService.Load();
            var projection = new ProjectionViewModel(settings);
            var main = new MainViewModel(projection, settings);

            desktop.MainWindow = new MainWindow { DataContext = main };
        }

        base.OnFrameworkInitializationCompleted();
    }

    /// <summary>Applique « mazava » (clair) ou « maizina » (sombre).</summary>
    public void ApplyTheme(string theme) =>
        RequestedThemeVariant = theme == AppSettings.ThemeDark
            ? ThemeVariant.Dark
            : ThemeVariant.Light;
}
