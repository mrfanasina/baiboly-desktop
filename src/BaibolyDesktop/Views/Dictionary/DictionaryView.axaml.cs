using Avalonia.Controls;
using Avalonia.Input;
using BaibolyDesktop.ViewModels;

namespace BaibolyDesktop.Views.Dictionary;

/// <summary>Dictionnaire biblique : recherche, fiche et occurrences.</summary>
public partial class DictionaryView : UserControl
{
    public DictionaryView()
    {
        InitializeComponent();
    }

    private void OnDictionarySearchKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter || DataContext is not MainViewModel vm) return;
        vm.DictionaryPage.SearchCommand.Execute(null);
        e.Handled = true;
    }
}
