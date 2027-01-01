using System.Diagnostics;
using System.Globalization;

namespace Lekuk.Platform;

/// <summary>Bunyi lewat pemutar yang sudah ada di desktop: PulseAudio, PipeWire, lalu ALSA.</summary>
public sealed class SoundOutput : IDisposable
{
    private volatile bool _stopped;
    private Process? _process;

    private SoundOutput() { }

    public static SoundOutput? Play(byte[] wave, bool loop = false, Action? ended = null)
    {
        if (wave.Length == 0) return null;
        // Folder milik pengguna sendiri; berkasnya dihapus begitu selesai.
        string folder = Environment.GetEnvironmentVariable("XDG_RUNTIME_DIR") is { Length: > 0 } own && Directory.Exists(own) ? own : Path.GetTempPath(), file = Path.Combine(folder, "kcgnotch-" + Guid.NewGuid().ToString("N") + ".wav");
        try { File.WriteAllBytes(file, wave); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return null; }
        return Start(file, 1, loop, () => { ended?.Invoke(); try { File.Delete(file); } catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { } });
    }

    public static SoundOutput? PlayFile(string path, double volume, Action done, TimeSpan from = default) => File.Exists(path) ? Start(path, volume, false, done, from) : null;

    /// <summary>Panjang berkas suara; null bila tidak ada program yang bisa membacanya.</summary>
    public static TimeSpan? LengthOf(string path) =>
        double.TryParse(Tools.Read("ffprobe", "-v", "error", "-show_entries", "format=duration", "-of", "csv=p=0", path)?.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out double seconds) && seconds is > 0 and < 1e7 ? TimeSpan.FromSeconds(seconds) : null;
    public static void PlayNamed(string name) => Tools.Run("canberra-gtk-play", "-i", name);

    /// <summary>MP3 dan sejenisnya butuh pemutar yang bisa membukanya.</summary>
    private static (string Program, string[] Arguments)? Player(string file, double volume, TimeSpan from)
    {
        string level = Math.Round(Math.Clamp(volume, 0, 1) * 100).ToString(CultureInfo.InvariantCulture);
        string start = from.TotalSeconds.ToString("0.###", CultureInfo.InvariantCulture);
        bool wave = Path.GetExtension(file).Equals(".wav", StringComparison.OrdinalIgnoreCase);
        bool rich = !wave || from > TimeSpan.Zero; // paplay selalu mulai dari awal
        if (rich && Tools.Has("mpv")) return ("mpv", ["--no-video", "--really-quiet", "--no-terminal", "--script-opts=mpris-disable=yes", "--volume=" + level, "--start=" + start, "--", file]);
        if (rich && Tools.Has("ffplay")) return ("ffplay", ["-nodisp", "-autoexit", "-loglevel", "quiet", "-volume", level, "-ss", start, file]);
        if (Tools.Has("paplay")) return ("paplay", ["--volume=" + Math.Round(Math.Clamp(volume, 0, 1) * 65536).ToString(CultureInfo.InvariantCulture), "--client-name=KCG Notch", "--", file]);
        if (Tools.Has("pw-play")) return ("pw-play", ["--volume=" + Math.Clamp(volume, 0, 1).ToString("0.00", CultureInfo.InvariantCulture), file]);
        if (Tools.Has("gst-play-1.0")) return ("gst-play-1.0", ["-q", "--volume=" + Math.Clamp(volume, 0, 1).ToString("0.00", CultureInfo.InvariantCulture), file]);
        return wave && Tools.Has("aplay") ? ("aplay", ["-q", file]) : null;
    }

    private static SoundOutput? Start(string file, double volume, bool loop, Action done, TimeSpan from = default)
    {
        if (Player(file, volume, from) is not var (program, arguments)) { done(); return null; }
        var sound = new SoundOutput();
        _ = Task.Run(async () =>
        {
            try
            {
                do
                {
                    sound._process = Tools.Follow(program, _ => { }, arguments);
                    if (sound._process is null) break;
                    await sound._process.WaitForExitAsync();
                } while (loop && !sound._stopped);
            }
            catch (InvalidOperationException) { } // dihentikan pengguna
            done();
        });
        return sound;
    }

    public void Dispose()
    {
        _stopped = true;
        try { if (_process is { HasExited: false } p) p.Kill(true); }
        catch (Exception ex) when (Tools.IsFailure(ex)) { }
    }
}

public static class DesktopChoices
{
    /// <summary>Pengguna tidak mematikan animasi di pengaturan desktopnya.</summary>
    public static bool AnimationsOn => !(Tools.Read("gsettings", "get", "org.gnome.desktop.interface", "enable-animations") ?? "").Contains("false");
}
