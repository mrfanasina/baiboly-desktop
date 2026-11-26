using Avalonia.Controls;
using Avalonia.Input;
using BaibolyDesktop.ViewModels;

namespace BaibolyDesktop.Views.Home;

/// <summary>Accueil : raccourcis, lecture du jour, recherche express.</summary>
public partial class HomeView : UserControl
{
    public HomeView()
    {
        InitializeComponent();
    }

    private void OnSearchKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter || DataContext is not MainViewModel vm) return;

        // Détecteur global : "Lev 5:1-6", "Sal 1", "FFPM 790" ouvrent
        // directement ; le reste lance la recherche plein texte.
        vm.OpenDetectedOrSearchCommand.Execute(null);
        e.Handled = true;
    }
}
