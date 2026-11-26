using System.Collections.Specialized;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using BaibolyDesktop.ViewModels;

namespace BaibolyDesktop.Views.Dialogs;

public partial class AiChatWindow : Window
{
    private AiChatViewModel? _viewModel;

    public AiChatWindow()
    {
        InitializeComponent();

        DataContextChanged += (_, _) => Attach();
        Opened += (_, _) =>
        {
            DraftBox.Focus();
            ScrollToEnd();
        };
    }

    private void Attach()
    {
        if (_viewModel is not null)
            _viewModel.Messages.CollectionChanged -= OnMessagesChanged;

        _viewModel = DataContext as AiChatViewModel;

        if (_viewModel is not null)
            _viewModel.Messages.CollectionChanged += OnMessagesChanged;

        ScrollToEnd();
    }

    private void OnMessagesChanged(object? sender, NotifyCollectionChangedEventArgs e) =>
        ScrollToEnd();

    private void ScrollToEnd() =>
        Dispatcher.UIThread.Post(() => ChatScroll.ScrollToEnd(), DispatcherPriority.Background);

    private void OnDraftKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter || e.KeyModifiers.HasFlag(KeyModifiers.Shift))
            return;

        if (DataContext is AiChatViewModel vm && vm.SendCommand.CanExecute(null))
            vm.SendCommand.Execute(null);

        e.Handled = true;
    }

    private async void OnCopyTranscriptClick(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not AiChatViewModel vm) return;
        var text = vm.BuildTranscript();
        if (text.Length == 0) return;

        var clipboard = TopLevel.GetTopLevel(this)?.Clipboard;
        if (clipboard is not null)
            await clipboard.SetTextAsync(text);
        vm.Status = "Voadika ny resaka.";
    }

    /// <summary>Ouvre la fenêtre et envoie directement la question (menu verset).</summary>
    public async Task AskAsync(string prompt)
    {
        if (DataContext is not AiChatViewModel vm) return;
        await vm.AskAsync(prompt);
    }
}
