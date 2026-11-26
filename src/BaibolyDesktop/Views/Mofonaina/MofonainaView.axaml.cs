using Avalonia.Controls;
using Avalonia.Interactivity;

namespace BaibolyDesktop.Views.Mofonaina;

public partial class MofonainaView : UserControl
{
    public MofonainaView()
    {
        InitializeComponent();
    }

    /// <summary>Le lien « Mofonaina » amène au texte récupéré.</summary>
    private void OnArticleClick(object? sender, RoutedEventArgs e) =>
        ArticleCard.BringIntoView();
}
