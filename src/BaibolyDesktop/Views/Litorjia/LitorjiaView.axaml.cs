using Avalonia.Controls;
using Avalonia.Interactivity;
using BaibolyDesktop.ViewModels;

namespace BaibolyDesktop.Views.Litorjia;

/// <summary>Litorjia : gabarits, arbre du programme et import/export JSON.</summary>
public partial class LitorjiaView : UserControl
{
    public LitorjiaView()
    {
        InitializeComponent();
    }

    private void OnShowRichClick(object? sender, RoutedEventArgs e)
    {
        if (DataContext is MainViewModel vm)
            vm.LitorjiaPage.ShowSimpleTemplate = false;
    }

    private void OnShowSimpleClick(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not MainViewModel vm) return;
        vm.FandaharanaPage.EnsureLoaded();
        vm.FandaharanaPage.EnsureChoices();
        vm.LitorjiaPage.ShowSimpleTemplate = true;
    }

    /// <summary>Construit le JSON du programme et le copie.</summary>
    private async void OnCopyExportClick(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not MainViewModel vm) return;

        vm.LitorjiaPage.CopyExportCommand.Execute(null);
        var text = vm.LitorjiaPage.ExportText;
        if (string.IsNullOrWhiteSpace(text)) return;

        var clipboard = TopLevel.GetTopLevel(this)?.Clipboard;
        if (clipboard is null) return;

        await clipboard.SetTextAsync(text);
        vm.LitorjiaPage.Status = "Voadika ny JSON.";
    }
}
