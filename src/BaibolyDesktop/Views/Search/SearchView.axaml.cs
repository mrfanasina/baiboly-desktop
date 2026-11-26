using Avalonia.Controls;
using Avalonia.Input;
using BaibolyDesktop.ViewModels;

namespace BaibolyDesktop.Views.Search;

/// <summary>Recherche plein écran (mots, références, hira).</summary>
public partial class SearchView : UserControl
{
    public SearchView()
    {
        InitializeComponent();
    }

    private void OnSearchKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter || DataContext is not MainViewModel vm) return;

        // Même détecteur que l'accueil : une référence ou un hira s'ouvre
        // directement, un mot simple part en recherche plein texte.
        vm.OpenDetectedOrSearchCommand.Execute(null);
        e.Handled = true;
    }
}
