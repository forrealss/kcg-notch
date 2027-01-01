using Lekuk.Platform;

namespace Lekuk.Linux.Tests;

public sealed class SystemReaderTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("lekuk-sistem-").FullName;
    private readonly SystemReader _reader;
    public SystemReaderTests() => _reader = new(_root);
    public void Dispose() => Directory.Delete(_root, true);

    private void Put(string path, string text)
    {
        string file = Path.Combine(_root, path);
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        File.WriteAllText(file, text + "\n");
    }

    private void Supply(string name, params (string File, string Value)[] values)
    {
        foreach (var (file, value) in values) Put($"sys/class/power_supply/{name}/{file}", value);
    }

    [Fact]
    public void Cpu_counts_waiting_for_disk_as_idle_and_ignores_guest_time()
    {
        Put("proc/stat", "cpu  100 0 100 700 100 0 0 0 50 0\ncpu0 1 1 1 1");
        Assert.Null(_reader.SampleCpu());
        Put("proc/stat", "cpu  130 0 120 740 110 0 0 0 80 0\ncpu0 1 1 1 1");
        Assert.Equal(50, _reader.SampleCpu());
        Assert.Null(_reader.SampleCpu()); // tidak ada waktu yang berlalu
    }

    [Fact]
    public void Memory_uses_what_is_available_not_what_is_free()
    {
        Put("proc/meminfo", "MemTotal:       16777216 kB\nMemFree:          100000 kB\nMemAvailable:   12582912 kB");
        var memory = _reader.Memory()!.Value;
        Assert.Equal((25, 4.0, 16.0), (memory.Percent, memory.UsedGB, memory.TotalGB));
    }

    [Fact]
    public void Missing_files_mean_a_desktop_without_sensors()
    {
        Assert.Null(_reader.SampleCpu());
        Assert.Null(_reader.Memory());
        Assert.Null(_reader.Temperature());
        Assert.Equal(new(null, true, false), _reader.Power());
    }

    [Fact]
    public void Laptop_battery_reports_time_left_and_skips_the_mouse()
    {
        Supply("AC", ("type", "Mains"), ("online", "0"));
        Supply("BAT0", ("type", "Battery"), ("status", "Discharging"), ("capacity", "48"), ("energy_now", "30000000"), ("energy_full", "60000000"), ("power_now", "10000000"));
        Supply("hidpp_battery_0", ("type", "Battery"), ("scope", "Device"), ("capacity", "5"), ("status", "Discharging"));
        Put("sys/firmware/acpi/platform_profile", "low-power");
        Assert.Equal(new(48, false, true, TimeSpan.FromHours(3)), _reader.Power());
    }

    [Fact]
    public void Two_batteries_are_weighed_by_size()
    {
        Supply("AC", ("type", "Mains"), ("online", "1"));
        Supply("BAT0", ("type", "Battery"), ("status", "Charging"), ("capacity", "100"), ("charge_now", "1000"), ("charge_full", "1000"));
        Supply("BAT1", ("type", "Battery"), ("status", "Charging"), ("capacity", "0"), ("charge_now", "0"), ("charge_full", "3000"));
        Assert.Equal(new(25, true, false), _reader.Power());
    }

    [Fact]
    public void Temperature_comes_from_the_processor()
    {
        Put("sys/class/hwmon/hwmon0/name", "nvme");
        Put("sys/class/hwmon/hwmon0/temp1_input", "30000");
        Put("sys/class/hwmon/hwmon1/name", "k10temp");
        Put("sys/class/hwmon/hwmon1/temp1_input", "61500");
        Assert.Equal(62, _reader.Temperature());
    }
}
