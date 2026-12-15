using System;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Threading;
using BaibolyDesktop.Models;
using BaibolyDesktop.ViewModels;

namespace BaibolyDesktop.Views.Projection;

/// <summary>
/// Feuille du présentateur (comme un bottom sheet mobile) : elle s'ouvre depuis
/// le bas par-dessus la fenêtre existante, sans fermer celle-ci, et couvre
/// toute la fenêtre quand elle est ouverte. Elle partage le ProjectionViewModel
/// affiché par la fenêtre de projection.
/// </summary>
public partial class PresenterSheet : UserControl
{
    private const int DurationMs = 280;
    private DispatcherTimer? _timer;
    private bool _open;
    private bool _hideAtEnd;
    private DateTime _started;
    private double _fromY, _toY, _fromScrim, _toScrim;

    /// <summary>Dans la fenêtre de projection, choisir une vignette referme la
    /// feuille pour laisser voir la diapositive choisie. Dans la fenêtre
    /// principale, le présentateur garde la feuille ouverte.</summary>
    public bool AutoCloseOnPick { get; set; }

    public bool IsOpen => _open;

    private TranslateTransform SheetMove => (TranslateTransform)Sheet.RenderTransform!;

    public PresenterSheet()
    {
        InitializeComponent();
    }

    public void Open()
    {
        if (_open) return;
        _open = true;
        Root.IsVisible = true;

        var height = Math.Max(Bounds.Height, 640);
        SheetMove.Y = height;
        Scrim.Opacity = 0;
        Animate(height, 0, 0, 1, hideAtEnd: false);
    }

    public void Close()
    {
        if (!_open) return;
        _open = false;

        var height = Math.Max(Bounds.Height, 640);
        Animate(SheetMove.Y, height, Scrim.Opacity, 0, hideAtEnd: true);
    }

    public void Toggle()
    {
        if (_open) Close();
        else Open();
    }

    private void Animate(double fromY, double toY, double fromScrim, double toScrim,
        bool hideAtEnd)
    {
        _timer?.Stop();
        _fromY = fromY;
        _toY = toY;
        _fromScrim = fromScrim;
        _toScrim = toScrim;
        _hideAtEnd = hideAtEnd;
        _started = DateTime.UtcNow;

        _timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(15) };
        _timer.Tick += OnTick;
        _timer.Start();
    }

    private void OnTick(object? sender, EventArgs e)
    {
        var progress = Math.Clamp(
            (DateTime.UtcNow - _started).TotalMilliseconds / DurationMs, 0, 1);
        var eased = 1 - Math.Pow(1 - progress, 3);

        SheetMove.Y = _fromY + (_toY - _fromY) * eased;
        Scrim.Opacity = _fromScrim + (_toScrim - _fromScrim) * eased;

        if (progress < 1) return;

        _timer?.Stop();
        _timer = null;
        if (_hideAtEnd)
        {
            _hideAtEnd = false;
            Root.IsVisible = false;
        }
    }

    private void OnScrimPressed(object? sender, Avalonia.Input.PointerPressedEventArgs e) =>
        Close();

    private void OnCloseClick(object? sender, RoutedEventArgs e) => Close();

    private void OnSlideClick(object? sender, RoutedEventArgs e)
    {
        if (sender is not Button { DataContext: ProjectionSlide slide }) return;
        if (DataContext is ProjectionViewModel projection)
        {
            projection.Select(slide.Number - 1);
            if (AutoCloseOnPick) Close();
        }
    }
}
