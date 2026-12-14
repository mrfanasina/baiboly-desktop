using Avalonia.Controls;
using Avalonia.Interactivity;

namespace BaibolyDesktop.Views.Dialogs;

/// <summary>Confirmation modale minimale, utilisée par la suppression des notes.</summary>
public partial class ConfirmDialog : Window
{
    public ConfirmDialog()
    {
        InitializeComponent();
    }

    public ConfirmDialog(string title, string message) : this()
    {
        TitleText.Text = title;
        MessageText.Text = message;
    }

    private void OnConfirmClick(object? sender, RoutedEventArgs e) => Close(true);

    private void OnCancelClick(object? sender, RoutedEventArgs e) => Close(false);
}
