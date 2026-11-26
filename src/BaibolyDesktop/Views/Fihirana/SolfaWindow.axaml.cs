using Avalonia.Controls;
using Avalonia.Interactivity;
using BaibolyDesktop.Models;
using BaibolyDesktop.ViewModels;

namespace BaibolyDesktop.Views.Fihirana;

/// <summary>
/// Fenêtre séparée qui affiche la partition solfa du hira ouvert.
/// Réutilisée si on rouvre le solfa d'un autre chant.
/// </summary>
public partial class SolfaWindow : Window
{
    public SolfaWindow()
    {
        InitializeComponent();
    }

    public SolfaWindow(Song song, string authors, SolfaSheet sheet) : this()
    {
        Load(song, authors, sheet);
    }

    public void Load(Song song, string authors, SolfaSheet sheet)
    {
        DataContext = new SolfaViewModel(song, authors, sheet);
        Title = $"Solfa — {song.Category.ToUpperInvariant()} {song.Number}";
    }

    private void OnCloseClick(object? sender, RoutedEventArgs e) => Close();
}
