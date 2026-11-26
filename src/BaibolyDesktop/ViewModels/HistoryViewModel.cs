using System;
using System.Collections.ObjectModel;
using BaibolyDesktop.Data;
using BaibolyDesktop.Models;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace BaibolyDesktop.ViewModels;

/// <summary>
/// Équivalent HistoryActivity / HistoryManageActivity : tout l'historique
/// de lecture, avec suppression ligne par ligne et effacement complet.
/// </summary>
public partial class HistoryViewModel : ObservableObject
{
    private readonly BibleDatabase _db = new();
    private readonly Action<History> _open;

    [ObservableProperty] private string _status = "";

    public ObservableCollection<History> Items { get; } = new();
    public bool HasItems => Items.Count > 0;
    public bool IsEmpty => Items.Count == 0;
    public bool HasStatus => Status.Length > 0;

    public HistoryViewModel(Action<History> open) => _open = open;

    partial void OnStatusChanged(string value) => OnPropertyChanged(nameof(HasStatus));

    public void Load()
    {
        try
        {
            Items.Clear();
            foreach (var item in _db.GetRecentHistory(200))
                Items.Add(item);
            Status = Items.Count == 0 ? "" : $"{Items.Count} vakiteny efa novakiana.";
        }
        catch (Exception ex)
        {
            Status = "Historique : " + ex.Message;
        }
        OnPropertyChanged(nameof(HasItems));
        OnPropertyChanged(nameof(IsEmpty));
    }

    [RelayCommand]
    private void Open(History? item)
    {
        if (item is not null) _open(item);
    }

    [RelayCommand]
    private void Delete(History? item)
    {
        if (item is null) return;
        try
        {
            _db.DeleteHistory(item.Id);
            Items.Remove(item);
            Status = "Voafafa : " + item.Reading;
        }
        catch (Exception ex)
        {
            Status = "Fafana : " + ex.Message;
        }
        OnPropertyChanged(nameof(HasItems));
        OnPropertyChanged(nameof(IsEmpty));
    }

    [RelayCommand]
    private void Clear()
    {
        if (Items.Count == 0) return;
        try
        {
            _db.ClearHistory();
            Items.Clear();
            Status = "Voafafa ny historique manontolo.";
        }
        catch (Exception ex)
        {
            Status = "Fafana : " + ex.Message;
        }
        OnPropertyChanged(nameof(HasItems));
        OnPropertyChanged(nameof(IsEmpty));
    }
}
