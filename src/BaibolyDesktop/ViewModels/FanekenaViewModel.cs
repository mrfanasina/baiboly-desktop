using System.Collections.ObjectModel;
using System.Linq;
using BaibolyDesktop.Data;
using BaibolyDesktop.Models;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace BaibolyDesktop.ViewModels;

/// <summary>
/// Portage de FanekenaFragment / FanekenaActivity : liste des
/// fanekem-pinoana avec pastille et extrait, puis lecture du texte en
/// entier (serif, justifié) avec copie et navigation d'un credo à l'autre.
/// </summary>
public partial class FanekenaViewModel : ObservableObject
{
    private readonly WorshipDatabase _db = new();
    private bool _loaded;

    [ObservableProperty] private ObservableCollection<Creed> _creeds = new();
    [ObservableProperty] private Creed? _selected;
    [ObservableProperty] private string _status = "";

    public bool IsList => Selected is null;
    public bool IsCreed => Selected is not null;

    partial void OnSelectedChanged(Creed? value)
    {
        OnPropertyChanged(nameof(IsList));
        OnPropertyChanged(nameof(IsCreed));
    }

    public void EnsureLoaded()
    {
        if (_loaded) return;
        _loaded = true;

        Creeds = new ObservableCollection<Creed>(_db.GetCreeds());
        if (Creeds.Count == 0) Status = "Tsy misy fanekena hita.";
    }

    [RelayCommand]
    private void Open(Creed? creed)
    {
        if (creed is not null) Selected = creed;
    }

    /// <summary>Ouvre un fanekena par son code ("v1", "v2"…), depuis un programme.</summary>
    public bool OpenByCode(string? code)
    {
        EnsureLoaded();
        var target = (code ?? "").Trim();
        if (target.Length == 0) return false;

        var creed = Creeds.FirstOrDefault(c =>
                        string.Equals(c.Code, target, System.StringComparison.OrdinalIgnoreCase))
                    ?? Creeds.FirstOrDefault(c => c.Badge == target);
        if (creed is null) return false;

        Selected = creed;
        return true;
    }

    [RelayCommand]
    private void Close() => Selected = null;

    [RelayCommand]
    private void Next()
    {
        if (Selected is null || Creeds.Count == 0) return;
        var index = Creeds.IndexOf(Selected);
        if (index >= 0 && index < Creeds.Count - 1) Selected = Creeds[index + 1];
    }

    [RelayCommand]
    private void Previous()
    {
        if (Selected is null || Creeds.Count == 0) return;
        var index = Creeds.IndexOf(Selected);
        if (index > 0) Selected = Creeds[index - 1];
    }

    public string BuildClipboardText() =>
        Selected is null ? "" : $"{Selected.DisplayName} : {Selected.Text}";
}
