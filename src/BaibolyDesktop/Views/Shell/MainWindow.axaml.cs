using System;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using BaibolyDesktop.Services;
using BaibolyDesktop.ViewModels;
using BaibolyDesktop.Views.Dialogs;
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
        if (DataContext is MainViewModel vm)
            vm.OpenAiRequested += OnOpenAiRequested;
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
                case Key.OemComma:
                    vm.GoSettingsCommand.Execute(null);
                    e.Handled = true;
                    break;
            }
            return;
        }

        if (e.Key == Key.Escape && vm.IsReaderFullscreen)
        {
            vm.CloseFullscreenCommand.Execute(null);
            e.Handled = true;
        }
    }

    private void OnProjectionClick(object? sender, RoutedEventArgs e)
    {
        // Déjà ouverte → on la ramène au premier plan (comportement
        // attendu sur un PC de projection en salle).
        if (_projectionWindow is { IsVisible: true })
        {
            _projectionWindow.Activate();
            return;
        }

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
