using System.Diagnostics;
using System.Globalization;
using System.Text.RegularExpressions;

namespace Lekuk.Platform;

/// <summary>Volume perangkat keluaran bawaan lewat pactl, yang melayani PulseAudio dan PipeWire. Dikerjakan berurutan di latar belakang.</summary>
public sealed class AudioControl : IDisposable
{
    private readonly object _gate = new();
    private Task _work = Task.CompletedTask;
    private Process? _events;
    private int _reading;
    private bool _fromKey;
    private AudioState _last = new();

    public event Action<AudioState>? Changed;

    public void Start() => Queue(() =>
    {
        _events = Tools.Follow("pactl", line => { if (line.Contains("sink") || line.Contains("server")) Soon(); }, "subscribe");
        Read();
    });

    public void SetVolume(float value) => Queue(() => Tools.Run("pactl", "set-sink-volume", "@DEFAULT_SINK@", Math.Round(Math.Clamp(value, 0, 1) * 100).ToString(CultureInfo.InvariantCulture) + "%"));
    public void SetMuted(bool value) => Queue(() => Tools.Run("pactl", "set-sink-mute", "@DEFAULT_SINK@", value ? "1" : "0"));

    public void Step(bool up) => Queue(() =>
    {
        float next = Math.Clamp((_last.Volume ?? 0) + (up ? 0.02f : -0.02f), 0, 1);
        if (up && _last.Muted) Tools.Run("pactl", "set-sink-mute", "@DEFAULT_SINK@", "0");
        Tools.Run("pactl", "set-sink-volume", "@DEFAULT_SINK@", Math.Round(next * 100).ToString(CultureInfo.InvariantCulture) + "%");
        _fromKey = true;
        Read();
    });

    public void ToggleMute() => Queue(() => { Tools.Run("pactl", "set-sink-mute", "@DEFAULT_SINK@", "toggle"); _fromKey = true; Read(); });

    private void Queue(Action work) { lock (_gate) _work = _work.ContinueWith(_ => work(), TaskScheduler.Default); }

    // Menggeser volume memicu puluhan kabar; cukup dibaca sekali.
    private void Soon()
    {
        if (Interlocked.Exchange(ref _reading, 1) == 1) return;
        Task.Delay(40).ContinueWith(_ => { Interlocked.Exchange(ref _reading, 0); Queue(Read); }, TaskScheduler.Default);
    }

    private void Read()
    {
        var (devices, current) = AudioLinks.Outputs();
        var state = new AudioState(ReadVolume(Tools.Read("pactl", "get-sink-volume", "@DEFAULT_SINK@")), Tools.Read("pactl", "get-sink-mute", "@DEFAULT_SINK@")?.Contains("yes") == true, devices.FirstOrDefault(d => d.Id == current), _fromKey);
        _fromKey = false;
        if (state == _last) return;
        _last = state with { FromKey = false };
        Changed?.Invoke(state);
    }

    internal static float? ReadVolume(string? text) => text is not null && Regex.Match(text, @"(\d+)%") is { Success: true } m ? Math.Clamp(int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture) / 100f, 0, 1) : null;

    public void Dispose() => Tools.Stop(_events);
}

public static class AudioLinks
{
    public static (AudioDevice[] Devices, string Current) Outputs() => (ReadSinks(Tools.Read("pactl", "list", "sinks") ?? ""), (Tools.Read("pactl", "get-default-sink") ?? "").Trim());

    internal static AudioDevice[] ReadSinks(string text)
    {
        var found = new List<AudioDevice>();
        foreach (string block in Regex.Split(text, @"^Sink #", RegexOptions.Multiline).Skip(1))
        {
            string Value(string name) => Regex.Match(block, @"^\s*" + Regex.Escape(name) + @"[:=]\s*(.+)$", RegexOptions.Multiline) is { Success: true } m ? m.Groups[1].Value.Trim() : "";
            string id = Value("Name"), port = Value("Active Port");
            if (id.Length == 0) continue;
            string kind = Value("device.form_factor").Trim('"');
            found.Add(new(id, Value("Description") is { Length: > 0 } name ? name : id, port.Contains("headphone", StringComparison.OrdinalIgnoreCase) || port.Contains("headset", StringComparison.OrdinalIgnoreCase) || kind is "headset" or "headphone" || id.StartsWith("bluez_output", StringComparison.Ordinal) && kind is "" or "hands-free"));
        }
        return [.. found];
    }

    /// <summary>Yang sedang berbunyi ikut dipindahkan, sama seperti di Windows.</summary>
    public static bool Use(string id)
    {
        if (!Tools.Run("pactl", "set-default-sink", id)) return false;
        foreach (string line in (Tools.Read("pactl", "list", "short", "sink-inputs") ?? "").Split('\n', StringSplitOptions.RemoveEmptyEntries)) Tools.Run("pactl", "move-sink-input", line.Split('\t')[0], id);
        return true;
    }

    /// <summary>Di Linux penyambungannya selalu lewat BlueZ, jadi jalur ini cukup dianggap ada.</summary>
    public static int Count(string address) => 1;
}

/// <summary>Kecerahan layar bawaan laptop.</summary>
public sealed class BrightnessControl : IDisposable
{
    private const string Root = "/sys/class/backlight";
    private Timer? _timer;
    private int? _last;

    public event Action<int>? Changed;

    public int? Start()
    {
        _last = Read();
        // Kernel tidak mengabarkan perubahan lewat berkas ini, dan membacanya sangat murah.
        if (_last is not null) _timer = new(_ => { if (Read() is { } now && now != _last) { _last = now; Changed?.Invoke(now); } }, null, 700, 700);
        return _last;
    }

    private static string? Device() => Directory.Exists(Root) ? Directory.EnumerateDirectories(Root).OrderByDescending(d => Most(d)).FirstOrDefault() : null;
    private static long Most(string device) => Number(Path.Combine(device, "max_brightness")) ?? 0;
    private static long? Number(string file)
    {
        try { return long.TryParse(File.ReadAllText(file).Trim(), out long n) ? n : null; }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return null; }
    }

    public static int? Read() => Device() is { } device && Most(device) is > 0 and var most && Number(Path.Combine(device, "brightness")) is { } now ? (int)Math.Round(100.0 * now / most) : null;

    public void Set(int percent)
    {
        if (Device() is not { } device) return;
        _last = percent;
        uint value = (uint)Math.Max(1, Math.Round(Most(device) * Math.Clamp(percent, 0, 100) / 100.0));
        string name = Path.GetFileName(device);
        // logind mengizinkan pengguna yang sedang masuk mengubahnya tanpa hak root.
        _ = Task.Run(async () => await Bus.SendAsync(await Bus.SystemAsync(), "org.freedesktop.login1", "/org/freedesktop/login1/session/auto", "org.freedesktop.login1.Session", "SetBrightness", "ssu",
            (ref w) => { w.WriteString("backlight"); w.WriteString(name); w.WriteUInt32(value); }));
    }

    public void Dispose() => _timer?.Dispose();
}
