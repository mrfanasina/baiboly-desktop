using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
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
            // Un seul ProjectionViewModel est partagé par :
            //  - la fenêtre contrôle (lecture / navigation)
            //  - la fenêtre de projection (écran 2, plein écran)
            //  - le serveur WebSocket (commandes du mobile)
            // Quel que soit l'émetteur (clavier du PC ou téléphone),
            // c'est ce ViewModel qui pilote l'affichage projeté.
            var projection = new ProjectionViewModel();
            var main = new MainViewModel(projection);

            desktop.MainWindow = new MainWindow { DataContext = main };
        }

        base.OnFrameworkInitializationCompleted();
    }
}
