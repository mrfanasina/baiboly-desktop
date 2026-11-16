using System.Globalization;
using System.Net.Http;
using System.Text.RegularExpressions;
using AngleSharp.Html.Parser;
using BaibolyDesktop.Models;

namespace BaibolyDesktop.Services;

/// <summary>
/// Portage de com.fa.baiboly.data.MofonainaRepository.
///
/// 1. Cache local : si le contenu du jour est déjà téléchargé, on l'utilise
///    (aucun accès réseau).
/// 2. Sinon : page d'accueil https://www.fjkm.mg → lien de la méditation
///    du jour → page article → scraping.
///
/// Mêmes sélecteurs, même timeout et même contrôle « est-ce aujourd'hui ? »
/// que côté mobile.
/// </summary>
public class MofonainaRepository
{
    public const string DefaultUrl = "https://www.fjkm.mg";

    private static readonly HttpClient Http = CreateClient();
    private readonly MofonainaScraper _scraper = new();
    private readonly HtmlParser _parser = new();
    private readonly string _cacheDirectory;
    private readonly string _cacheFile;
    private readonly string _archiveDirectory;

    public MofonainaRepository(string? cacheDirectory = null)
    {
        _cacheDirectory = cacheDirectory ?? Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "BaibolyDesktop");
        _cacheFile = Path.Combine(_cacheDirectory, "mofonaina.html");
        // Archive hors-ligne : un fichier par jour, consultable sans réseau.
        _archiveDirectory = Path.Combine(_cacheDirectory, "mofonaina");
    }

    private static HttpClient CreateClient()
    {
        var client = new HttpClient { Timeout = TimeSpan.FromSeconds(20) };
        client.DefaultRequestHeaders.UserAgent.ParseAdd(
            "Mozilla/5.0 (compatible; BaibolyDesktop/1.0; +https://www.fjkm.mg)");
        return client;
    }

    /// <summary>
    /// Contenu du jour : cache si à jour, sinon téléchargement + mise en cache.
    /// </summary>
    public async Task<MofonainaData> GetAsync(
        string url = DefaultUrl,
        CancellationToken cancellationToken = default)
    {
        if (TryReadCache(out var cachedHtml, out var cachedDate) && IsToday(cachedDate))
        {
            var cached = _scraper.Scrape(cachedHtml!);
            SaveArchive(cachedHtml!, cachedDate, cached.Title);
            return cached;
        }

        var (articleHtml, date) = await FetchArticleAsync(url, cancellationToken);
        SaveCache(articleHtml, date);
        var data = _scraper.Scrape(articleHtml);
        SaveArchive(articleHtml, date, data.Title);
        return data;
    }

    // ===== Archive hors-ligne des jours précédents =====

    /// <summary>Jours déjà téléchargés, du plus récent au plus ancien.</summary>
    public IReadOnlyList<MofonainaArchiveEntry> GetArchive()
    {
        var entries = new List<MofonainaArchiveEntry>();
        try
        {
            if (!Directory.Exists(_archiveDirectory)) return entries;

            foreach (var file in Directory.EnumerateFiles(_archiveDirectory, "*.html"))
            {
                var name = Path.GetFileNameWithoutExtension(file);
                if (!DateOnly.TryParseExact(name, "yyyy-MM-dd", CultureInfo.InvariantCulture,
                        DateTimeStyles.None, out var date))
                    continue;

                string? title = null;
                try
                {
                    using var reader = new StreamReader(file);
                    reader.ReadLine();          // date brute
                    title = reader.ReadLine();  // titre
                }
                catch
                {
                    // Fichier illisible : on garde au moins la date.
                }

                entries.Add(new MofonainaArchiveEntry
                {
                    Date = date,
                    Label = $"{date.Day} {MonthName(date.Month)} {date.Year}",
                    Title = string.IsNullOrWhiteSpace(title) ? null : title,
                    FilePath = file
                });
            }
        }
        catch
        {
            // L'archive ne doit jamais bloquer l'accueil.
        }

        entries.Sort((a, b) => b.Date.CompareTo(a.Date));
        return entries;
    }

    /// <summary>Relit un jour archivé, sans aucun accès réseau.</summary>
    public MofonainaData? ReadArchive(MofonainaArchiveEntry entry)
    {
        try
        {
            if (!File.Exists(entry.FilePath)) return null;

            var content = File.ReadAllText(entry.FilePath);
            var first = content.IndexOf('\n');
            if (first < 0) return null;
            var second = content.IndexOf('\n', first + 1);
            if (second < 0) return null;

            return _scraper.Scrape(content[(second + 1)..]);
        }
        catch
        {
            return null;
        }
    }

    /// <summary>Télécharge et met en cache, sans parser (équivalent de sync()).</summary>
    public async Task SyncAsync(string url = DefaultUrl, CancellationToken cancellationToken = default)
    {
        if (TryReadCache(out var cachedHtml, out var cachedDate) && IsToday(cachedDate))
        {
            SaveArchive(cachedHtml!, cachedDate, _scraper.Scrape(cachedHtml!).Title);
            return;
        }

        var (articleHtml, date) = await FetchArticleAsync(url, cancellationToken);
        SaveCache(articleHtml, date);
        SaveArchive(articleHtml, date, _scraper.Scrape(articleHtml).Title);
    }

    private async Task<(string Html, string? Date)> FetchArticleAsync(
        string url,
        CancellationToken cancellationToken)
    {
        // 🌐 1. Page d'accueil → lien de la méditation du jour
        var homeHtml = await Http.GetStringAsync(url, cancellationToken);
        var homeDoc = _parser.ParseDocument(homeHtml);

        var link = homeDoc.QuerySelector("div.get-started.text-start.text-lg-end > a")
                   ?? homeDoc.QuerySelector("a.btn");
        if (link is null) throw new InvalidOperationException("Main link not found");

        var href = link.GetAttribute("href");
        if (string.IsNullOrWhiteSpace(href))
            throw new InvalidOperationException("Main link has no href");

        var articleUrl = new Uri(new Uri(url), href);

        // 🌐 2. Page article
        var articleHtml = await Http.GetStringAsync(articleUrl, cancellationToken);
        return (articleHtml, ExtractDate(articleHtml));
    }

    /// <summary>Date affichée dans div.post-content h5 ("… faha 13 Novambra 2026").</summary>
    private string? ExtractDate(string html)
    {
        var doc = _parser.ParseDocument(html);
        var content = doc.QuerySelector("div.post-content");
        return content?.QuerySelector("h5")?.TextContent;
    }

    /// <summary>Le cache correspond-il à la date du jour ?</summary>
    private static bool IsToday(string? rawDate) =>
        TryParseDate(rawDate, out var date) && date == DateOnly.FromDateTime(DateTime.Now);

    /// <summary>"Mofonaina anio: Zoma, faha 13 Novambra 2026" → 2026-11-13.</summary>
    private static bool TryParseDate(string? rawDate, out DateOnly date)
    {
        date = default;
        try
        {
            if (string.IsNullOrWhiteSpace(rawDate)) return false;

            var text = Regex.Replace(rawDate, ".*faha", "");
            text = Regex.Replace(text, @"\s+", " ").Trim();

            var parts = text.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length < 3) return false;

            var day = int.Parse(parts[0], CultureInfo.InvariantCulture);
            var month = MapMonth(parts[1]);
            var year = int.Parse(parts[2], CultureInfo.InvariantCulture);

            date = new DateOnly(year, month, day);
            return true;
        }
        catch
        {
            return false;
        }
    }

    private bool TryReadCache(out string? html, out string? date)
    {
        html = null;
        date = null;
        try
        {
            if (!File.Exists(_cacheFile)) return false;

            var content = File.ReadAllText(_cacheFile);
            var firstNewline = content.IndexOf('\n');
            if (firstNewline < 0) return false;

            date = content[..firstNewline];
            html = content[(firstNewline + 1)..];
            return true;
        }
        catch
        {
            return false;
        }
    }

    private void SaveCache(string html, string? date)
    {
        try
        {
            Directory.CreateDirectory(_cacheDirectory);
            File.WriteAllText(_cacheFile, (date ?? "").Replace('\n', ' ') + "\n" + html);
        }
        catch
        {
            // Le cache ne doit jamais bloquer l'affichage.
        }
    }

    /// <summary>Copie le HTML du jour dans l'archive datée (une fois par jour).</summary>
    private void SaveArchive(string html, string? rawDate, string? title)
    {
        try
        {
            if (!TryParseDate(rawDate, out var date)) return;

            Directory.CreateDirectory(_archiveDirectory);
            var file = Path.Combine(_archiveDirectory, $"{date:yyyy-MM-dd}.html");

            var header = (rawDate ?? "").Replace('\n', ' ').Trim()
                         + "\n" + (title ?? "").Replace('\n', ' ').Trim()
                         + "\n";
            File.WriteAllText(file, header + html);
        }
        catch
        {
            // L'archive est un plus : elle ne doit jamais bloquer l'affichage.
        }
    }

    private static string MonthName(int month) => month switch
    {
        1 => "Janoary", 2 => "Febroary", 3 => "Martsa", 4 => "Aprily",
        5 => "Mey", 6 => "Jona", 7 => "Jolay", 8 => "Aogositra",
        9 => "Septambra", 10 => "Oktobra", 11 => "Novambra", 12 => "Desambra",
        _ => ""
    };

    private static int MapMonth(string month) => month.ToLowerInvariant() switch
    {
        "janoary" => 1,
        "febroary" => 2,
        "martsa" => 3,
        "aprily" => 4,
        "mey" => 5,
        "jona" => 6,
        "jolay" => 7,
        "aogositra" => 8,
        "septambra" => 9,
        "oktobra" => 10,
        "novambra" => 11,
        "desambra" => 12,
        _ => 1
    };
}
