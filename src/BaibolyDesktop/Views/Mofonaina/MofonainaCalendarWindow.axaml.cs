using System.ComponentModel;
using Avalonia.Controls;
using BaibolyDesktop.ViewModels;

namespace BaibolyDesktop.Views.Mofonaina;

/// <summary>
/// Calendrier / liste annuelle : la fenêtre suit l'état IsOpen du ViewModel
/// (bouton de fermeture dans l'en-tête, ou Échap).
/// </summary>
public partial class MofonainaCalendarWindow : Window
{
    private MofonainaCalendarViewModel? _viewModel;

    public MofonainaCalendarWindow()
    {
        InitializeComponent();
        DataContextChanged += (_, _) => Attach();
    }

    private void Attach()
    {
        if (_viewModel is not null)
            _viewModel.PropertyChanged -= OnViewModelChanged;

        _viewModel = DataContext as MofonainaCalendarViewModel;
        if (_viewModel is null) return;

        _viewModel.PropertyChanged += OnViewModelChanged;
        _viewModel.IsOpen = true;
    }

    private void OnViewModelChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(MofonainaCalendarViewModel.IsOpen) &&
            _viewModel is { IsOpen: false })
        {
            Close();
        }
    }

    protected override void OnClosed(System.EventArgs e)
    {
        if (_viewModel is not null)
            _viewModel.PropertyChanged -= OnViewModelChanged;
        base.OnClosed(e);
    }
}
