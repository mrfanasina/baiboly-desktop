using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Interactivity;
using BaibolyDesktop.ViewModels;

namespace BaibolyDesktop.Views.Fanekena;

/// <summary>Fanekena : texte de la confession de foi et copie.</summary>
public partial class FanekenaView : UserControl
{
    public FanekenaView()
    {
        InitializeComponent();
    }

    private async void OnCopyCreedClick(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not MainViewModel vm) return;
        await CopyAsync(vm.Fanekena.BuildClipboardText());
        vm.Status = "Voadika";
    }

    private async Task CopyAsync(string text)
    {
        if (string.IsNullOrWhiteSpace(text)) return;
        var clipboard = TopLevel.GetTopLevel(this)?.Clipboard;
        if (clipboard is not null) await clipboard.SetTextAsync(text);
    }
}
