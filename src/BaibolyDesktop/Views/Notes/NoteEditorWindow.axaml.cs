using System;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using BaibolyDesktop.Controls;
using BaibolyDesktop.Models;
using BaibolyDesktop.ViewModels;
using BaibolyDesktop.Views.Dialogs;

namespace BaibolyDesktop.Views.Notes;

/// <summary>
/// Fenêtre d'édition d'une note. Le texte est saisi à gauche, le rendu
/// (titres, citation, listes, gras/italique/couleurs) s'affiche à droite.
/// </summary>
public partial class NoteEditorWindow : Window
{
    private readonly NoteEditorViewModel _viewModel;
    private readonly Action? _onSaved;

    public NoteEditorWindow() : this(new Note(), null)
    {
    }

    public NoteEditorWindow(Note note, Action? onSaved)
    {
        InitializeComponent();

        _onSaved = onSaved;
        _viewModel = new NoteEditorViewModel(note);
        _viewModel.PreviewChanged += RefreshPreview;
        DataContext = _viewModel;

        Opened += (_, _) =>
        {
            BodyBox.Focus();
            RefreshPreview();
        };
    }

    private void RefreshPreview()
    {
        PreviewHost.Content = NoteRichText.Build(_viewModel.CurrentLines, 16);
    }

    private void OnBlockClick(object? sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: string block }) return;
        _viewModel.SetBlock(BodyBox.SelectionStart, BodyBox.SelectionEnd, block);
        BodyBox.Focus();
    }

    private void OnToggleCheckClick(object? sender, RoutedEventArgs e)
    {
        _viewModel.ToggleChecked(BodyBox.SelectionStart, BodyBox.SelectionEnd);
        BodyBox.Focus();
    }

    private void OnColorClick(object? sender, RoutedEventArgs e)
    {
        if (sender is Button { DataContext: NoteColorOption option })
            _viewModel.SelectedColor = option;
    }

    // =====================================================
    // STYLES DE LA SÉLECTION (gras, italique, souligné, couleur)
    // =====================================================

    private void OnBoldClick(object? sender, RoutedEventArgs e) => ApplyStyle(_viewModel.ToggleBold);

    private void OnItalicClick(object? sender, RoutedEventArgs e) => ApplyStyle(_viewModel.ToggleItalic);

    private void OnUnderlineClick(object? sender, RoutedEventArgs e) => ApplyStyle(_viewModel.ToggleUnderline);

    private void OnTextColorClick(object? sender, RoutedEventArgs e)
    {
        if (sender is not Button { DataContext: TextColorOption option }) return;
        _viewModel.ApplyTextColor(BodyBox.SelectionStart, BodyBox.SelectionEnd, option.Hex);
        BodyBox.Focus();
    }

    private void ApplyStyle(Action<int, int> apply)
    {
        apply(BodyBox.SelectionStart, BodyBox.SelectionEnd);
        BodyBox.Focus();
    }

    /// <summary>Ctrl+B / Ctrl+I / Ctrl+U : mêmes raccourcis qu'un traitement de texte.</summary>
    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.KeyModifiers.HasFlag(KeyModifiers.Control))
        {
            switch (e.Key)
            {
                case Key.B:
                    _viewModel.ToggleBold(BodyBox.SelectionStart, BodyBox.SelectionEnd);
                    e.Handled = true;
                    return;
                case Key.I:
                    _viewModel.ToggleItalic(BodyBox.SelectionStart, BodyBox.SelectionEnd);
                    e.Handled = true;
                    return;
                case Key.U:
                    _viewModel.ToggleUnderline(BodyBox.SelectionStart, BodyBox.SelectionEnd);
                    e.Handled = true;
                    return;
            }
        }

        base.OnKeyDown(e);
    }

    private void OnSaveClick(object? sender, RoutedEventArgs e)
    {
        if (!_viewModel.Save()) return;
        _onSaved?.Invoke();
        Close();
    }

    private async void OnDeleteClick(object? sender, RoutedEventArgs e)
    {
        if (_viewModel.IsNew) { Close(); return; }

        var owner = TopLevel.GetTopLevel(this) as Window;
        if (owner is null) return;

        var label = string.IsNullOrWhiteSpace(_viewModel.Note.RefLabel)
            ? "ity fanamarihana ity"
            : _viewModel.Note.RefLabel;
        var confirm = new ConfirmDialog("Fafao ilay fanamarihana ?",
            $"Ny fanamarihana amin'ny {label} dia ho lasa tanteraka.");
        var accepted = await confirm.ShowDialog<bool>(owner);
        if (!accepted) return;

        _viewModel.Delete();
        _onSaved?.Invoke();
        Close();
    }

    private void OnCloseClick(object? sender, RoutedEventArgs e) => Close();
}
