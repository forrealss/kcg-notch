using System.Globalization;
using Lekuk.Core;

namespace Lekuk.Linux;

/// <summary>Daya, beban, dan suhu dari /proc dan /sys. Semuanya bisa dibaca pengguna biasa, tanpa hak root.</summary>
/// <param name="root">Akar sistem berkas; diganti hanya saat pengujian.</param>
public sealed class SystemReader(string root = "/")
{
    private static readonly string[] CpuSensors = ["coretemp", "k10temp", "zenpower", "cpu_thermal"];
    private long _idle, _total;

    /// <summary>Beban CPU sejak panggilan sebelumnya; null pada panggilan pertama.</summary>
    public int? SampleCpu()
    {
        var parts = Read("proc/stat")?.Split('\n')[0].Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (parts is not ["cpu", _, _, _, _, ..]) return null;
        // user nice system idle iowait irq softirq steal; dua kolom guest sesudahnya sudah termasuk user.
        long[] times = [.. parts.Skip(1).Take(8).Select(p => Number(p) ?? 0)];
        long total = times.Sum(), idle = times[3] + times.ElementAtOrDefault(4);
        long idleDelta = idle - _idle, totalDelta = total - _total;
        bool first = _total == 0;
        (_idle, _total) = (idle, total);
        if (first || totalDelta <= 0) return null;
        return (int)Math.Round(Math.Clamp(100.0 * (totalDelta - idleDelta) / totalDelta, 0, 100));
    }

    public MemoryState? Memory()
    {
        long? total = null, available = null;
        foreach (string line in Read("proc/meminfo")?.Split('\n') ?? [])
        {
            if (line.StartsWith("MemTotal:", StringComparison.Ordinal)) total = Kilobytes(line);
            else if (line.StartsWith("MemAvailable:", StringComparison.Ordinal)) available = Kilobytes(line);
        }
        if (total is not > 0 || available is not { } free) return null;
        const double gb = 1 << 20;
        long used = Math.Max(0, total.Value - free);
        return new((int)Math.Round(100.0 * used / total.Value), used / gb, total.Value / gb);

        static long? Kilobytes(string line) => line.Split(' ', StringSplitOptions.RemoveEmptyEntries) is [_, var value, ..] ? Number(value) : null;
    }

    public PowerState Power()
    {
        bool saver = Read("sys/firmware/acpi/platform_profile") == "low-power", mains = false, discharging = false;
        var levels = new List<(double Now, double Full, double Rate, int? Percent)>();
        foreach (string supply in Folders("sys/class/power_supply"))
        {
            string? Value(string name) => ReadFile(Path.Combine(supply, name));
            if (Value("type") != "Battery") { mains |= Value("online") == "1"; continue; }
            // Tetikus dan headset nirkabel juga muncul di sini, tetapi bukan baterai komputernya.
            if (Value("scope") == "Device" || Value("present") == "0") continue;
            discharging |= Value("status") == "Discharging";
            string unit = Value("energy_full") is null ? "charge" : "energy", rate = unit == "energy" ? "power_now" : "current_now";
            levels.Add((Number(Value(unit + "_now")) ?? 0, Number(Value(unit + "_full")) ?? 0, Math.Abs((double)(Number(Value(rate)) ?? 0)), (int?)Number(Value("capacity"))));
        }
        if (levels.Count == 0) return new(null, true, saver);

        double now = levels.Sum(l => l.Now), full = levels.Sum(l => l.Full), used = levels.Sum(l => l.Rate);
        // Satu baterai memakai angka dari kernel, supaya sama dengan yang tampil di desktopnya.
        double? percent = levels is [{ Percent: { } single }] ? single : full > 0 ? 100 * now / full : levels.Average(l => l.Percent);
        TimeSpan? left = discharging && used > 0 && now > 0 && now / used < 72 ? TimeSpan.FromHours(now / used) : null;
        return new(percent is { } p ? (int)Math.Round(Math.Clamp(p, 0, 100)) : null, mains || !discharging, saver, left);
    }

    /// <summary>Suhu prosesor dalam Celsius, atau null bila sensornya tidak ada.</summary>
    public int? Temperature()
    {
        foreach (string sensor in Folders("sys/class/hwmon"))
            if (CpuSensors.Contains(ReadFile(Path.Combine(sensor, "name"))) && Number(ReadFile(Path.Combine(sensor, "temp1_input"))) is { } milli and > 0 and < 130_000)
                return (int)Math.Round(milli / 1000.0);
        return null;
    }

    private IEnumerable<string> Folders(string path)
    {
        try { return [.. Directory.EnumerateDirectories(Path.Combine(root, path)).Order(StringComparer.Ordinal)]; }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return []; }
    }

    private string? Read(string path) => ReadFile(Path.Combine(root, path));

    // Sensor bisa hilang di tengah pembacaan, misalnya saat baterai dilepas atau komputer baru bangun.
    private static string? ReadFile(string path)
    {
        try { return File.Exists(path) ? File.ReadAllText(path).Trim() : null; }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return null; }
    }

    private static long? Number(string? text) => long.TryParse(text, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out long value) ? value : null;
}
