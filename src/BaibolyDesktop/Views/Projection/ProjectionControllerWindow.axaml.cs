using System;
using System.ComponentModel;
using Avalonia.Controls;
using BaibolyDesktop.ViewModels;

namespace BaibolyDesktop.Views.Projection;

/// <summary>
/// Petit contrôleur flottant : toujours au-dessus, il permet d'avancer, de
/// reculer, de noircir l'écran et de SAUTER directement à une diapositive
/// (numéro ou clic dans la liste). Il ne possède pas de deck : il pilote le
/// ProjectionViewModel partagé, comme le mobile.
/// </summary>
public partial class ProjectionControllerWindow : Window
{
    private ProjectionViewModel? _projection;
    private bool _syncing;

    public ProjectionControllerWindow()
    {
        InitializeComponent();
    }

    public ProjectionControllerWindow(ProjectionViewModel projection) : this()
    {
        DataContext = projection;
        _projection = projection;
        projection.PropertyChanged += OnProjectionChanged;
        Opened += (_, _) => SyncSelection();
        Closed += (_, _) => projection.PropertyChanged -= OnProjectionChanged;
    }

    private void OnProjectionChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(ProjectionViewModel.CurrentIndex) or
            nameof(ProjectionViewModel.Slides))
        {
            SyncSelection();
        }
    }

    /// <summary>La liste suit toujours la diapositive affichée.</summary>
    private void SyncSelection()
    {
        if (_projection is null) return;

        _syncing = true;
        try
        {
            var index = _projection.CurrentIndex;
            if (index >= 0 && index < SlideList.ItemCount)
                SlideList.SelectedIndex = index;
            else
                SlideList.SelectedIndex = -1;
        }
        finally
        {
            _syncing = false;
        }
    }

    /// <summary>Un clic dans la liste saute directement à cette diapositive.</summary>
    private void OnSlideSelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (_syncing || _projection is null) return;
        if (SlideList.SelectedIndex >= 0)
            _projection.Select(SlideList.SelectedIndex);
    }
}
