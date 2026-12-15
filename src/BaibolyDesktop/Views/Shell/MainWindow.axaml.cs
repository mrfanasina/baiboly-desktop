using System;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using BaibolyDesktop.Models;
using BaibolyDesktop.Services;
using BaibolyDesktop.ViewModels;
using BaibolyDesktop.Views.Dialogs;
using BaibolyDesktop.Views.Mofonaina;
using BaibolyDesktop.Views.Notes;
using BaibolyDesktop.Views.Projection;

namespace BaibolyDesktop.Views.Shell;

/// <summary>
/// Coquille de l'application : sidebar, contenu (une vue par écran),
/// panneau de projection et fenêtre de projection sur le 2e écran.
/// </summary>
public partial class MainWindow : Window
{
    private ProjectionWindow? _projectionWindow;
    private AiChatWindow? _aiWindow;
    private MofonainaCalendarWindow? _calendarWindow;

    public MainWindow()
    {
        InitializeComponent();

        DataContextChanged += (_, _) => AttachViewModel();
        Opened += async (_, _) =>
        {
            if (DataContext is MainViewModel vm)
            {
                if (vm.Settings.RememberWindow &&
                    vm.Settings.WindowWidth >= MinWidth &&
                    vm.Settings.WindowHeight >= MinHeight)
                {
                    Width = vm.Settings.WindowWidth;
                    Height = vm.Settings.WindowHeight;
                }

                await vm.LoadAsync();
            }
        };
        Closing += OnClosing;

        // Raccourcis clavier globaux (Tunnel : ils passent avant les champs).
        AddHandler(KeyDownEvent, OnWindowKeyDown, RoutingStrategies.Tunnel);
    }

    private void AttachViewModel()
    {
        if (DataContext is not MainViewModel vm) return;
        vm.OpenAiRequested += OnOpenAiRequested;
        vm.OpenNoteRequested += OnOpenNoteRequested;
        vm.OpenCalendarRequested += OnOpenCalendarRequested;
        vm.PowerPointRequested += OnPowerPointRequested;
        vm.ProjectionControllerRequested += OnProjectionControllerRequested;
    }

    // =====================================================
    // PRÉSENTATEUR (feuille basse dans la fenêtre principale)
    // =====================================================

    private void OnProjectionControllerRequested()
    {
        if (DataContext is not MainViewModel vm) return;
        vm.EnsureProjectionSources();
        PresenterSheet.Open();
    }

    // =====================================================
    // POWERPOINT (enregistrement du deck projeté)
    // =====================================================

    private async void OnPowerPointRequested()
    {
        if (DataContext is MainViewModel vm) await ExportPowerPointAsync(vm);
    }

    private async Task ExportPowerPointAsync(MainViewModel vm)
    {
        if (!vm.Projection.CanExport)
        {
            vm.Status = "Tsy misy votoaty azo avadika : projeter un verset, un hira ou un programme.";
            return;
        }

        var file = await StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = "Enregistrer la projection en PowerPoint",
            SuggestedFileName = vm.Projection.SuggestedFileName,
            DefaultExtension = "pptx",
            ShowOverwritePrompt = true,
            FileTypeChoices = new[]
            {
                new FilePickerFileType("PowerPoint") { Patterns = new[] { "*.pptx" } }
            }
        });

        if (file is null) return;

        var path = file.TryGetLocalPath();
        if (string.IsNullOrWhiteSpace(path))
        {
            vm.Status = "Tsy afaka manoratra any amin'io toerana io.";
            return;
        }
        if (!path.EndsWith(".pptx", StringComparison.OrdinalIgnoreCase)) path += ".pptx";

        vm.Status = vm.Projection.ExportPowerPoint(path, out var error)
            ? $"PowerPoint vita : {path}"
            : "Tsy afaka nanoratra ny PowerPoint : " + error;
    }

    /// <summary>Calendrier / liste annuelle Mofonaina : une seule fenêtre réutilisée.</summary>
    private void OnOpenCalendarRequested()
    {
        if (DataContext is not MainViewModel vm) return;

        if (_calendarWindow is { IsVisible: true })
        {
            _calendarWindow.Activate();
            return;
        }

        _calendarWindow = new MofonainaCalendarWindow { DataContext = vm.CalendarPage };
        _calendarWindow.Closed += (_, _) =>
        {
            vm.CalendarPage.IsOpen = false;
            _calendarWindow = null;
        };
        _calendarWindow.Show(this);
    }

    /// <summary>Éditeur de note : note existante ou brouillon vierge.</summary>
    private async void OnOpenNoteRequested(Note? note)
    {
        if (DataContext is not MainViewModel vm) return;

        var window = new NoteEditorWindow(note ?? new Note(), vm.NotesPage.Refresh);
        await window.ShowDialog(this);
    }

    private void OnClosing(object? sender, WindowClosingEventArgs e)
    {
        if (DataContext is not MainViewModel vm) return;

        vm.Settings.WindowWidth = Width;
        vm.Settings.WindowHeight = Height;
        SettingsService.Save(vm.Settings);
    }

    // =====================================================
    // CHAT IA (fenêtre unique réutilisée)
    // =====================================================

    private async void OnOpenAiRequested(string? prompt)
    {
        if (_aiWindow is null || !_aiWindow.IsVisible)
        {
            _aiWindow = new AiChatWindow { DataContext = new AiChatViewModel() };
            _aiWindow.Closed += (_, _) => _aiWindow = null;
            _aiWindow.Show(this);
        }
        else
        {
            _aiWindow.Activate();
        }

        if (!string.IsNullOrWhiteSpace(prompt))
            await _aiWindow.AskAsync(prompt);
    }

    private void OnWindowKeyDown(object? sender, KeyEventArgs e)
    {
        if (DataContext is not MainViewModel vm) return;

        if (e.Key == Key.Escape && PresenterSheet.IsOpen)
        {
            PresenterSheet.Close();
            e.Handled = true;
            return;
        }

        if (e.KeyModifiers.HasFlag(KeyModifiers.Control))
        {
            switch (e.Key)
            {
                case Key.K:
                    vm.GoSearchCommand.Execute(null);
                    e.Handled = true;
                    break;
                case Key.I:
                    vm.OpenAiChatCommand.Execute(null);
                    e.Handled = true;
                    break;
                case Key.H:
                    vm.GoHistoryCommand.Execute(null);
                    e.Handled = true;
                    break;
                case Key.N:
                    vm.GoNotesCommand.Execute(null);
                    e.Handled = true;
                    break;
                case Key.OemComma:
                    vm.GoSettingsCommand.Execute(null);
                    e.Handled = true;
                    break;
                case Key.P:
                    vm.ToggleProjectionPanelCommand.Execute(null);
                    e.Handled = true;
                    break;
                case Key.D1:
                    vm.GoHomeCommand.Execute(null);
                    e.Handled = true;
                    break;
                case Key.D2:
                    vm.GoBibleCommand.Execute(null);
                    e.Handled = true;
                    break;
                case Key.D3:
                    vm.GoMofonainaCommand.Execute(null);
                    e.Handled = true;
                    break;
                case Key.D4:
                    vm.GoFihiranaCommand.Execute(null);
                    e.Handled = true;
                    break;
                case Key.D5:
                    vm.GoFanekenaCommand.Execute(null);
                    e.Handled = true;
                    break;
                case Key.D6:
                    vm.GoFandaharanaCommand.Execute(null);
                    e.Handled = true;
                    break;
                case Key.D7:
                    vm.GoLitorjiaCommand.Execute(null);
                    e.Handled = true;
                    break;
                case Key.D8:
                    vm.GoAinaCommand.Execute(null);
                    e.Handled = true;
                    break;
                case Key.D9:
                    vm.GoDictionaryCommand.Execute(null);
                    e.Handled = true;
                    break;
            }
            return;
        }

        // Raccourcis de la projection (clavier PC, sans Ctrl) :
        // ← / PagePréc = Teo aloha, → / PageSuiv = Manaraka,
        // Début / Fin = première / dernière diapositive, B = Mainty,
        // G = Présentateur, F5 = lancer la projection, + / - = taille du texte.
        // On ne les prend pas aux champs de saisie ni aux listes/curseurs.
        var source = e.Source;
        if (source is not (TextBox or ListBox or ListBoxItem or ComboBox or ComboBoxItem
            or Slider or TreeView or TreeViewItem or NumericUpDown or ScrollBar))
        {
            switch (e.Key)
            {
                case Key.Left or Key.PageUp:
                    vm.Projection.Previous();
                    e.Handled = true;
                    return;
                case Key.Right or Key.PageDown:
                    vm.Projection.Next();
                    e.Handled = true;
                    return;
                case Key.Home:
                    vm.Projection.First();
                    e.Handled = true;
                    return;
                case Key.End:
                    vm.Projection.Last();
                    e.Handled = true;
                    return;
                case Key.B:
                    vm.Projection.Blank();
                    e.Handled = true;
                    return;
                case Key.G:
                    PresenterSheet.Toggle();
                    e.Handled = true;
                    return;
                case Key.F5:
                    ShowProjectionWindow();
                    e.Handled = true;
                    return;
                case Key.OemPlus or Key.Add:
                    vm.Projection.IncreaseFont();
                    e.Handled = true;
                    return;
                case Key.OemMinus or Key.Subtract:
                    vm.Projection.DecreaseFont();
                    e.Handled = true;
                    return;
            }
        }

        if (e.Key == Key.Escape && vm.IsReaderFullscreen)
        {
            vm.CloseFullscreenCommand.Execute(null);
            e.Handled = true;
        }
    }

    private void OnProjectionClick(object? sender, RoutedEventArgs e) => ShowProjectionWindow();

    private void ShowProjectionWindow()
    {
        // Déjà ouverte → on la ramène au premier plan (comportement
        // attendu sur un PC de projection en salle).
        if (_projectionWindow is { IsVisible: true })
        {
            _projectionWindow.Activate();
            return;
        }

        if (DataContext is MainViewModel main) main.EnsureProjectionSources();
        _projectionWindow = new ProjectionWindow(
            (DataContext as MainViewModel)?.Projection ?? new ProjectionViewModel());
        _projectionWindow.Show();
    }

    // =====================================================
    // APPAIRAGE (bouton QR de la barre haute)
    // =====================================================

    private async void OnQrClick(object? sender, RoutedEventArgs e)
    {
        var url = (DataContext as MainViewModel)?.PairingUrl ?? "";
        var dialog = new QrDialog(url);
        await dialog.ShowDialog(this);
    }
}
