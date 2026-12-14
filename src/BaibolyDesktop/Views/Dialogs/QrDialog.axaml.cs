using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Media.Imaging;
using QRCoder;

namespace BaibolyDesktop.Views.Dialogs;

/// <summary>
/// Modal d'appairage : QR code réel (QRCoder, aucune dépendance graphique
/// native) qui contient l'URL du serveur de contrôle avec son token, plus
/// l'URL en clair pour la saisie manuelle.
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
        LoadQr();
    }

    public string Url { get; } = "";

    /// <summary>Génère le QR ; si le serveur est arrêté, on l'explique au lieu d'un carré vide.</summary>
    private void LoadQr()
    {
        if (!TryBuildQr(Url, out var bitmap))
        {
            QrImage.IsVisible = false;
            QrHint.Text = "Tsy mandeha ny serveur : tsy misy adiresy haseho.";
            QrHint.IsVisible = true;
            return;
        }

        QrImage.Source = bitmap;
        QrImage.IsVisible = true;
        QrHint.IsVisible = false;
    }

    /// <summary>PNG du QR code rendu par QRCoder, prêt pour le contrôle Image.</summary>
    private static bool TryBuildQr(string? url, out Bitmap bitmap)
    {
        bitmap = null!;
        if (string.IsNullOrWhiteSpace(url) || !url.StartsWith("http", System.StringComparison.OrdinalIgnoreCase))
            return false;

        try
        {
            using var generator = new QRCodeGenerator();
            using var data = generator.CreateQrCode(url, QRCodeGenerator.ECCLevel.Q);
            using var png = new PngByteQRCode(data);
            var bytes = png.GetGraphic(8);

            using var stream = new System.IO.MemoryStream(bytes);
            bitmap = new Bitmap(stream);
            return true;
        }
        catch
        {
            return false;
        }
    }

    private void OnCloseClick(object? sender, RoutedEventArgs e) => Close();
}
