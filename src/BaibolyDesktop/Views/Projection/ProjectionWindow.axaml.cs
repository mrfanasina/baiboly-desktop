using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using BaibolyDesktop.ViewModels;

namespace BaibolyDesktop.Views.Projection;

public partial class ProjectionWindow : Window
{
    public ProjectionWindow()
    {
        InitializeComponent();
    }

    public ProjectionWindow(ProjectionViewModel projection) : this()
    {
        DataContext = projection;
    }

    // =====================================================
    // FEUILLE DU PRÉSENTATEUR (bottom sheet plein écran)
    // =====================================================

    private void ToggleMenu() => PresenterSheet.Toggle();

    private void OnMenuClick(object? sender, RoutedEventArgs e) => ToggleMenu();

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);

        if (e.Key == Key.G)
        {
            ToggleMenu();
            e.Handled = true;
            return;
        }

        if (e.Key == Key.Escape && PresenterSheet.IsOpen)
        {
            PresenterSheet.Close();
            e.Handled = true;
            return;
        }

        if (DataContext is not ProjectionViewModel projection) return;

        switch (e.Key)
        {
            case Key.Left or Key.PageUp:
                projection.Previous();
                e.Handled = true;
                break;
            case Key.Right or Key.PageDown or Key.Space:
                projection.Next();
                e.Handled = true;
                break;
            case Key.Home:
                projection.First();
                e.Handled = true;
                break;
            case Key.End:
                projection.Last();
                e.Handled = true;
                break;
            case Key.B:
                projection.Blank();
                e.Handled = true;
                break;
        }
    }

    protected override void OnOpened(EventArgs e)
    {
        base.OnOpened(e);

        // Plein écran sur le 2e écran quand il y en a un ; sinon l'écran
        // principal (l'utilisateur pourra dézoomer / F11 comme sur le mobile).
        // TODO.md : vérifier le comportement avec des densités d'écran différentes
        // (les écrans secondaires de paroisse ont souvent un scaling exotique).
        try
        {
            var screens = Screens.All;
            var target = screens.Count > 1 ? screens[1] : screens.Count > 0 ? screens[0] : null;
            if (target is not null)
            {
                Position = new PixelPoint(target.Bounds.X, target.Bounds.Y);
                WindowState = WindowState.FullScreen;
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[Projection] position écran 2 : {ex.Message}");
        }

        // Garde-fou anti-fermeture accidentelle pendant le culte :
        // on veut vraiment fermer → clic sur la tâche ALT+F4 deux fois ?
        // TODO.md : traitement déterminé (confirm modal dans la fenêtre contrôle).
    }
}
