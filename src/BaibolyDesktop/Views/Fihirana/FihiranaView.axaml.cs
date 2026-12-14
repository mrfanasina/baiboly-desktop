using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using BaibolyDesktop.Models;
using BaibolyDesktop.ViewModels;
using BaibolyDesktop.Views.Notes;

namespace BaibolyDesktop.Views.Fihirana;

/// <summary>Fihirana : recherche, ouverture par numéro, copie du chant.</summary>
public partial class FihiranaView : UserControl
{
    private SolfaWindow? _solfaWindow;

    public FihiranaView()
    {
        InitializeComponent();
    }

    private void OnFihiranaSearchKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter || DataContext is not MainViewModel vm) return;
        vm.Fihirana.SearchCommand.Execute(null);
        e.Handled = true;
    }

    private void OnFihiranaNumberKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter || DataContext is not MainViewModel vm) return;
        vm.Fihirana.OpenNumberCommand.Execute(null);
        e.Handled = true;
    }

    /// <summary>Ouvre (ou réactualise) la partition solfa dans sa propre fenêtre.</summary>
    private void OnOpenSolfaClick(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not MainViewModel vm) return;

        var fihirana = vm.Fihirana;
        if (fihirana.SelectedSong is null || fihirana.Solfa is null) return;

        if (_solfaWindow is { IsVisible: true })
        {
            _solfaWindow.Load(fihirana.SelectedSong, fihirana.Authors, fihirana.Solfa);
            _solfaWindow.Activate();
            return;
        }

        _solfaWindow = new SolfaWindow(fihirana.SelectedSong, fihirana.Authors, fihirana.Solfa);
        _solfaWindow.Closed += (_, _) => _solfaWindow = null;

        if (TopLevel.GetTopLevel(this) is Window owner)
            _solfaWindow.Show(owner);
        else
            _solfaWindow.Show();
    }

    /// <summary>Note attachée au hira ouvert (équivalent mobile SongDetailActivity).</summary>
    private async void OnNoteSongClick(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not MainViewModel vm) return;
        var song = vm.Fihirana.SelectedSong;
        if (song is null) return;

        var owner = TopLevel.GetTopLevel(this) as Window;
        if (owner is null) return;

        var label = $"{song.Category.ToUpperInvariant()} {song.Number}";
        var note = Note.Draft(Note.TypeSong, label, "song:" + song.Id, label);
        var window = new NoteEditorWindow(note, vm.NotesPage.Refresh);
        await window.ShowDialog(owner);
    }

    /// <summary>Importe un fichier audio choisi sur le PC pour le hira ouvert.</summary>
    private async void OnImportAudioClick(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not MainViewModel vm) return;
        if (TopLevel.GetTopLevel(this)?.StorageProvider is not { } storage) return;

        var files = await storage.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = "Fichier audio",
            AllowMultiple = false,
            FileTypeFilter = new[]
            {
                new FilePickerFileType("Audio")
                {
                    Patterns = new[] { "*.mp3", "*.m4a", "*.ogg", "*.wav", "*.aac" }
                }
            }
        });

        if (files.Count == 0) return;
        var path = files[0].TryGetLocalPath();
        if (!string.IsNullOrWhiteSpace(path)) vm.Fihirana.ImportPlayback(path);
    }

    private async void OnCopySongClick(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not MainViewModel vm) return;
        await CopyAsync(vm.Fihirana.BuildClipboardText());
        vm.Fihirana.Status = "Voadika";
    }

    private async Task CopyAsync(string text)
    {
        if (string.IsNullOrWhiteSpace(text)) return;
        var clipboard = TopLevel.GetTopLevel(this)?.Clipboard;
        if (clipboard is not null) await clipboard.SetTextAsync(text);
    }
}
