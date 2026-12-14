using Avalonia.Controls;
using Avalonia.Interactivity;
using BaibolyDesktop.ViewModels;

namespace BaibolyDesktop.Views.Fandaharana;

/// <summary>Fandaharana : liste des programmes, items et session de lecture.</summary>
public partial class FandaharanaView : UserControl
{
    public FandaharanaView()
    {
        InitializeComponent();
    }

    /// <summary>Le nom du programme est édité dans une zone de texte libre.</summary>
    private void OnRenameProgramClick(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not MainViewModel vm) return;
        vm.FandaharanaPage.RenameProgramCommand.Execute(ProgramNameBox.Text ?? "");
    }
}
