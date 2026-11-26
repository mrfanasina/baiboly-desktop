using Avalonia.Controls;
using Avalonia.Interactivity;

namespace BaibolyDesktop.Views.Dialogs;

/// <summary>
/// Modal d'appairage : carré réservé au QR code (pas encore généré, aucune
/// dépendance ajoutée) avec l'URL du serveur de contrôle à sa base.
/// </summary>
public partial class QrDialog : Window
{
    public QrDialog()
    {
        InitializeComponent();
    }

    public QrDialog(string url) : this()
    {
        Url = url;
        DataContext = this;
    }

    public string Url { get; } = "";

    private void OnCloseClick(object? sender, RoutedEventArgs e) => Close();
}
