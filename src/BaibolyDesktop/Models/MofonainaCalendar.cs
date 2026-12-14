using Avalonia.Media;

namespace BaibolyDesktop.Models;

/// <summary>Case du calendrier Mofonaina / Perikopa (7 colonnes).</summary>
public class MofonainaCalendarDay
{
    public DateTime Date { get; init; }
    public int DayNumber { get; init; }
    public bool IsEmpty { get; init; }
    public bool IsToday { get; init; }
    public string Reading { get; init; } = "";
    public string PerikopaName { get; init; } = "";
    public string Season { get; init; } = "";
    public string SeasonColor { get; init; } = "#355C4A";
    public bool HasReading => !string.IsNullOrWhiteSpace(Reading);
    public bool HasPerikopa => !string.IsNullOrWhiteSpace(PerikopaName);

    public string Label => PerikopaName.Length > 0
        ? PerikopaName
        : Reading;

    public string Background => IsToday
        ? "#264653"
        : HasReading ? Blend(SeasonColor, 0.10) : "#FBFCFE";

    public string Foreground => IsToday ? "#FFFFFF" : "#24312F";
    public string DotColor => SeasonColor;

    public IBrush BackgroundBrush => ToBrush(Background);
    public IBrush ForegroundBrush => ToBrush(Foreground);
    public IBrush DotBrush => ToBrush(DotColor);

    private static IBrush ToBrush(string hex)
    {
        try { return new SolidColorBrush(Color.Parse(hex)); }
        catch { return new SolidColorBrush(Color.Parse("#FBFCFE")); }
    }

    private static string Blend(string hex, double ratio)
    {
        try
        {
            var color = hex.TrimStart('#');
            if (color.Length != 6) return "#F1F5F2";
            var r = Convert.ToInt32(color[..2], 16);
            var g = Convert.ToInt32(color.Substring(2, 2), 16);
            var b = Convert.ToInt32(color.Substring(4, 2), 16);
            r = (int)(255 + (r - 255) * ratio);
            g = (int)(250 + (g - 250) * ratio);
            b = (int)(252 + (b - 252) * ratio);
            return $"#{r:X2}{g:X2}{b:X2}";
        }
        catch { return "#F1F5F2"; }
    }
}

/// <summary>Ligne de la liste annuelle : en-tête de mois ou jour.</summary>
public class MofonainaYearEntry
{
    public bool IsHeader { get; init; }
    public string MonthLabel { get; init; } = "";
    public string Theme { get; init; } = "";
    public string DateLabel { get; init; } = "";
    public string Reading { get; init; } = "";
    public string PerikopaName { get; init; } = "";
    public string SeasonColor { get; init; } = "#355C4A";
    public bool IsToday { get; init; }

    public string Reference => Reading;

    public bool HasSeason => !string.IsNullOrWhiteSpace(SeasonColor);

    public IBrush SeasonBrush
    {
        get
        {
            try { return new SolidColorBrush(Color.Parse(SeasonColor)); }
            catch { return new SolidColorBrush(Color.Parse("#355C4A")); }
        }
    }
}
