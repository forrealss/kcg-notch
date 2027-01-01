using System.Collections.Concurrent;
using System.Diagnostics;
using System.Globalization;
using Lekuk.Core;

namespace Lekuk.Platform;

public sealed class SystemLoad
{
    private static readonly Linux.SystemReader Memory = new();
    private readonly Linux.SystemReader _reader = new();
    public int? SampleCpu() => _reader.SampleCpu();
    public static MemoryState? ReadMemory() => Memory.Memory();
}

/// <summary>Suhu, kipas, dan kartu grafis dari /sys, ditambah nvidia-smi bila ada.</summary>
public sealed class HardwareSensors(string root = "/") : IDisposable
{
    private readonly Linux.SystemReader _reader = new(root);

    public HardwareState Read(bool onBattery)
    {
        // Menanyai kartu NVIDIA yang sedang tidur akan membangunkannya, jadi tidak dilakukan saat memakai baterai.
        var gpus = Gpus().Concat(onBattery ? [] : Nvidia(Tools.Read("nvidia-smi", "--query-gpu=name,utilization.gpu,temperature.gpu,memory.total", "--format=csv,noheader,nounits"))).OrderByDescending(g => g.Discrete);
        return new(_reader.Temperature(), Speed(), [.. gpus]) { Fans = Fans() };
    }

    private double? Speed()
    {
        var speeds = Folders("sys/devices/system/cpu").Where(d => Path.GetFileName(d) is { } n && n.StartsWith("cpu", StringComparison.Ordinal) && n.Length > 3 && char.IsAsciiDigit(n[3])).Select(d => Number(Path.Combine(d, "cpufreq/scaling_cur_freq"))).OfType<long>().ToArray();
        return speeds.Length > 0 ? Math.Round(speeds.Max() / 1e6, 2) : null;
    }

    private int[] Fans() => [.. Folders("sys/class/hwmon").SelectMany(d => Enumerable.Range(1, 4).Select(i => Number(Path.Combine(d, $"fan{i}_input")))).OfType<long>().Where(r => r is >= 0 and <= 20000).Select(r => (int)r).Take(4)];

    private IEnumerable<GpuState> Gpus()
    {
        foreach (string card in Folders("sys/class/drm").Where(d => System.Text.RegularExpressions.Regex.IsMatch(Path.GetFileName(d), @"^card\d+$")))
        {
            string device = Path.Combine(card, "device");
            // amdgpu dan xe menyediakan angka bebannya; i915 tidak, tanpa hak root.
            if (Number(Path.Combine(device, "gpu_busy_percent")) is not { } busy) continue;
            string? sensor = Directory.Exists(Path.Combine(device, "hwmon")) ? Directory.EnumerateDirectories(Path.Combine(device, "hwmon")).FirstOrDefault() : null;
            long? heat = sensor is null ? null : Number(Path.Combine(sensor, "temp1_input")), fan = sensor is null ? null : Number(Path.Combine(sensor, "fan1_input")), memory = Number(Path.Combine(device, "mem_info_vram_total"));
            yield return new("AMD Radeon", memory > 2L << 30, (int)busy, heat is { } t ? (int)(t / 1000) : null, (int?)fan, memory is { } m ? Math.Round(m / (double)(1 << 30), 1) : null);
        }
    }

    internal static IEnumerable<GpuState> Nvidia(string? text)
    {
        foreach (string line in (text ?? "").Split('\n', StringSplitOptions.RemoveEmptyEntries))
        {
            var p = line.Split(',', StringSplitOptions.TrimEntries);
            if (p.Length < 4) continue;
            int? Value(string s) => int.TryParse(s, NumberStyles.None, CultureInfo.InvariantCulture, out int n) ? n : null;
            yield return new(p[0].StartsWith("NVIDIA", StringComparison.Ordinal) ? p[0] : "NVIDIA " + p[0], true, Value(p[1]), Value(p[2]), null, Value(p[3]) is { } mb ? Math.Round(mb / 1024.0, 1) : null);
        }
    }

    private string[] Folders(string path)
    {
        try { return [.. Directory.EnumerateDirectories(Path.Combine(root, path)).Order(StringComparer.Ordinal)]; }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return []; }
    }

    private static long? Number(string file)
    {
        try { return File.Exists(file) && long.TryParse(File.ReadAllText(file).Trim(), NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out long n) ? n : null; }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return null; }
    }

    public void Dispose() { }
}

/// <summary>Putaran kipas di Linux langsung dari kernel, jadi tidak perlu layanan tersendiri.</summary>
public static class SensorService
{
    public static bool IsInstalled => false;
    public static bool IsOffered => false;
    public static Task<SensorSetup> SetAsync(bool on) => Task.FromResult(SensorSetup.Refused);
    public static FanReading? Read(string pipe = "") => null;
}

/// <summary>Beban tiap proses dan tiap inti, dari /proc.</summary>
public sealed class ProcessLoad(string root = "/proc") : IDisposable
{
    private static readonly ConcurrentDictionary<string, string> Names = new();
    private readonly Dictionary<(int Id, long Started), (string Name, string Path)> _known = [];
    private Dictionary<(int Id, long Started), long> _times = [];
    private (long Idle, long Total)[] _cores = [];
    private long _at;

    public ProcessUse[] Read(bool gpu)
    {
        long now = Stopwatch.GetTimestamp();
        // Waktu proses dalam 1/100 detik per inti; persennya dari seluruh prosesor.
        double whole = _at == 0 ? 0 : Stopwatch.GetElapsedTime(_at, now).TotalSeconds * 100 * Environment.ProcessorCount;
        var (list, times) = (new List<ProcessUse>(), new Dictionary<(int, long), long>());
        foreach (string folder in Directory.Exists(root) ? Directory.EnumerateDirectories(root) : [])
        {
            if (!int.TryParse(Path.GetFileName(folder), out int id)) continue;
            try
            {
                if (ParseStat(File.ReadAllText(Path.Combine(folder, "stat"))) is not var (name, time, started, pages)) continue;
                var key = (id, started);
                times[key] = time;
                if (!_known.TryGetValue(key, out var known))
                {
                    string path = "";
                    try { path = File.ResolveLinkTarget(Path.Combine(folder, "exe"), false)?.FullName ?? ""; }
                    catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { } // milik pengguna lain
                    _known[key] = known = (path.Length > 0 ? Path.GetFileName(path) : name, path);
                }
                double cpu = whole > 0 && _times.TryGetValue(key, out long before) ? Math.Clamp((time - before) / whole * 100, 0, 100) : 0;
                list.Add(new(known.Name, known.Path, cpu, pages * Environment.SystemPageSize, 0));
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { } // prosesnya baru saja selesai
        }
        (_times, _at) = (times, now);
        foreach (var gone in _known.Keys.Where(k => !times.ContainsKey(k)).ToList()) _known.Remove(gone);
        return [.. list];
    }

    /// <summary>Nama proses ada di dalam kurung dan boleh memuat spasi atau kurung lagi, jadi dicari dari kurung terakhir.</summary>
    internal static (string Name, long Time, long Started, long Pages)? ParseStat(string text)
    {
        int open = text.IndexOf('('), close = text.LastIndexOf(')');
        if (open < 0 || close < open) return null;
        var p = text[(close + 1)..].Split(' ', StringSplitOptions.RemoveEmptyEntries);
        return p.Length > 21 && long.TryParse(p[11], out long user) && long.TryParse(p[12], out long system) && long.TryParse(p[19], out long started) && long.TryParse(p[21], out long pages) ? (text[(open + 1)..close], user + system, started, pages) : null;
    }

    public double[] Cores()
    {
        try
        {
            var now = File.ReadLines(Path.Combine(root, "stat")).Where(l => l.StartsWith("cpu", StringComparison.Ordinal) && l.Length > 3 && char.IsAsciiDigit(l[3])).Take(64)
                .Select(l => l.Split(' ', StringSplitOptions.RemoveEmptyEntries).Skip(1).Take(8).Select(long.Parse).ToArray()).Select(t => (Idle: t[3] + t.ElementAtOrDefault(4), Total: t.Sum())).ToArray();
            var before = _cores;
            _cores = now;
            return before.Length != now.Length ? [] : [.. now.Zip(before, (n, b) => n.Total <= b.Total ? 0 : Math.Clamp(100.0 * (n.Total - b.Total - (n.Idle - b.Idle)) / (n.Total - b.Total), 0, 100))];
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or FormatException) { return []; }
    }

    public static string Describe(string path) => Names.GetOrAdd(path, static p => DesktopFiles.IdOf([], p) is { Length: > 0 } id ? DesktopFiles.Get(id)?.Name ?? "" : "");
    public void Dispose() { }
}
