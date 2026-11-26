using System;
using System.Collections.ObjectModel;
using System.Linq;
using BaibolyDesktop.Models;

namespace BaibolyDesktop.ViewModels;

/// <summary>
/// Bloc Accueil : lecture du jour, thème du mois, perikopa et historique
/// récent. Les commandes d'ouverture restent dans le bloc Références.
/// </summary>
public partial class MainViewModel
{
    private void LoadHome()
    {
        var today = DateOnly.FromDateTime(DateTime.Now);
        MonthLabel = $"{MalagasyMonth(today.Month)} {today.Year}";
        DailyLabel = $"Vakiteny anio - {today:dd/MM/yyyy}";

        try
        {
            MonthTheme = _database.GetMonthTheme(today) ?? "";
            MemoryVerse = _database.GetMemoryVerse(today) ?? "";
        }
        catch (Exception ex)
        {
            Status = $"Accueil : {ex.Message}";
        }

        try
        {
            DailyReference = _database.GetDailyReading(today) ?? "";
            if (DailyReference.Length > 0)
            {
                var resolved = _database.ResolveReference(DailyReference);
                var first = resolved.Verses.FirstOrDefault();
                DailyPreview = first is null
                    ? ""
                    : (first.Text.Length > 190 ? first.Text[..190] + "…" : first.Text);
            }
        }
        catch (Exception ex)
        {
            DailyReference = "";
            DailyPreview = "Tsy afaka novakiana ny vakiteny : " + ex.Message;
        }

        try
        {
            var perikopa = _database.GetTodayOrNextPerikopa(today);
            PerikopaName = perikopa.Readings.Count > 0 ? perikopa.Name : "Tsy misy perikopa";
            PerikopaDetail = perikopa.Readings.Count > 0
                ? $"{perikopa.Date} - {perikopa.Season}"
                : "";
            PerikopaReadings = new ObservableCollection<string>(perikopa.Readings);
        }
        catch (Exception ex)
        {
            PerikopaName = "Perikopa";
            PerikopaDetail = ex.Message;
        }

        RefreshHistory();
    }

    private void RefreshHistory()
    {
        try
        {
            RecentHistory = new ObservableCollection<History>(_database.GetRecentHistory(6));
        }
        catch
        {
            RecentHistory = new ObservableCollection<History>();
        }
        OnPropertyChanged(nameof(HasHistory));
    }

    private static string MalagasyMonth(int month) => month switch
    {
        1 => "Janoary", 2 => "Febroary", 3 => "Martsa", 4 => "Aprily",
        5 => "May", 6 => "Jona", 7 => "Jolay", 8 => "Aogositra",
        9 => "Septambra", 10 => "Oktobra", 11 => "Novambra", 12 => "Desambra",
        _ => ""
    };
}
