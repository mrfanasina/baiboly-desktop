using Avalonia.Controls;
using Avalonia.Interactivity;
using BaibolyDesktop.Models;
using BaibolyDesktop.ViewModels;
using BaibolyDesktop.Views.Dialogs;

namespace BaibolyDesktop.Views.Notes;

/// <summary>Liste des notes : filtres, recherche, copie et suppression.</summary>
public partial class NotesView : UserControl
{
    public NotesView()
    {
        InitializeComponent();
    }

    private void OnNewNoteClick(object? sender, RoutedEventArgs e)
    {
        if (DataContext is MainViewModel vm) vm.OpenNoteCommand.Execute(null);
    }

    private async void OnCopyNoteClick(object? sender, RoutedEventArgs e)
    {
        if (sender is not Button { DataContext: Note note }) return;

        var clipboard = TopLevel.GetTopLevel(this)?.Clipboard;
        if (clipboard is not null)
            await clipboard.SetTextAsync(NotesViewModel.PlainTextOf(note));
    }

    private async void OnDeleteNoteClick(object? sender, RoutedEventArgs e)
    {
        if (sender is not Button { DataContext: Note note }) return;
        if (DataContext is not MainViewModel vm) return;

        var owner = TopLevel.GetTopLevel(this) as Window;
        if (owner is null) return;

        var confirm = new ConfirmDialog(
            "Fafao ilay fanamarihana ?",
            string.IsNullOrWhiteSpace(note.RefLabel)
                ? "Ny fanamarihana dia ho lasa tanteraka."
                : $"Ny fanamarihana amin'ny {note.RefLabel} dia ho lasa tanteraka.");
        var accepted = await confirm.ShowDialog<bool>(owner);
        if (accepted) vm.NotesPage.DeleteNoteCommand.Execute(note);
    }
}
