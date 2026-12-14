using System.Diagnostics;

namespace BaibolyDesktop.Services;

/// <summary>
/// Lecture audio des hira sur PC. Aucune dépendance native embarquée :
/// on s'appuie sur mpv/ffplay quand ils existent (Linux), sinon sur le
/// lecteur par défaut du système (Windows/macOS). Un seul morceau à la
/// fois, avec arrêt explicite depuis l'interface.
/// </summary>
public sealed class AudioPlayer
{
    private Process? _process;
    private bool _shellOpen;
    private bool _stopping;

    public event Action? StateChanged;

    /// <summary>Le morceau est arrivé à sa fin tout seul (pas un arrêt voulu).</summary>
    public event Action? PlaybackEnded;

    public string CurrentTitle { get; private set; } = "";
    public bool IsPlaying { get; private set; }
    public string Status { get; private set; } = "";

    private static readonly string? Mpv = FindExecutable("mpv");
    private static readonly string? Ffplay = FindExecutable("ffplay");

    public bool CanPlayInternally => Mpv is not null || Ffplay is not null;

    public void Play(string filePath, string title)
    {
        Stop();

        if (string.IsNullOrWhiteSpace(filePath) || !File.Exists(filePath))
        {
            Status = "Tsy hita ny fichier audio.";
            StateChanged?.Invoke();
            return;
        }

        try
        {
            if (Mpv is not null)
            {
                StartProcess(Mpv, $"--no-video --really-quiet \"{filePath}\"");
                _shellOpen = false;
            }
            else if (Ffplay is not null)
            {
                StartProcess(Ffplay, $"-nodisp -autoexit -loglevel quiet \"{filePath}\"");
                _shellOpen = false;
            }
            else
            {
                // Repli : lecteur par défaut du système (pas de contrôle
                // depuis l'app, mais la lecture démarre).
                Process.Start(new ProcessStartInfo(filePath) { UseShellExecute = true });
                _shellOpen = true;
                _process = null;
            }

            CurrentTitle = title;
            IsPlaying = true;
            Status = _shellOpen
                ? $"Mihira amin'ny mpilalao an'ny rafitra : {title}"
                : $"Mihira : {title}";
        }
        catch (Exception ex)
        {
            IsPlaying = false;
            Status = "Tsy afaka nitafa ny feo : " + ex.Message;
        }
        StateChanged?.Invoke();
    }

    private void StartProcess(string fileName, string arguments)
    {
        var info = new ProcessStartInfo(fileName, arguments)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardError = true,
            RedirectStandardOutput = true
        };
        _process = Process.Start(info);
        if (_process is null) throw new InvalidOperationException("mpv/ffplay tsy nisy.");

        _stopping = false;
        _process.EnableRaisingEvents = true;
        _process.Exited += (_, _) =>
        {
            if (_process is null || _stopping) return;
            IsPlaying = false;
            CurrentTitle = "";
            Status = "";
            StateChanged?.Invoke();
            PlaybackEnded?.Invoke();
        };
    }

    public void Stop()
    {
        _stopping = true;
        if (_process is not null)
        {
            try
            {
                if (!_process.HasExited) _process.Kill(entireProcessTree: true);
            }
            catch { }
            _process.Dispose();
            _process = null;
        }

        if (IsPlaying || _shellOpen)
        {
            IsPlaying = false;
            CurrentTitle = "";
            Status = _shellOpen ? "" : Status;
            _shellOpen = false;
            StateChanged?.Invoke();
        }
    }

    private static string? FindExecutable(string name)
    {
        try
        {
            var paths = Environment.GetEnvironmentVariable("PATH")?
                .Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries) ?? Array.Empty<string>();
            var ext = OperatingSystem.IsWindows() ? new[] { ".exe", "" } : new[] { "" };
            foreach (var directory in paths)
            {
                foreach (var suffix in ext)
                {
                    var candidate = Path.Combine(directory, name + suffix);
                    if (File.Exists(candidate)) return candidate;
                }
            }
        }
        catch { }
        return null;
    }
}
