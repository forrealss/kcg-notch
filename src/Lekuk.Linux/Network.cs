using System.Net.NetworkInformation;
using System.Text;
using Lekuk.Core.Control;
using Tmds.DBus.Protocol;

namespace Lekuk.Platform;

/// <summary>Wi-Fi, Bluetooth, dan hotspot lewat NetworkManager dan BlueZ. Semua event datang dari thread latar belakang.</summary>
public sealed class Connections : IDisposable
{
    internal const string Manager = "org.freedesktop.NetworkManager", ManagerPath = "/org/freedesktop/NetworkManager", BlueZ = "org.bluez";
    private const string HotspotName = "KCG Notch Hotspot", OldHotspotName = "HanzDeck Hotspot";
    private IDisposable? _watch;

    public event Action? Changed;
    public RadioStates Radios { get; private set; } = new(null, null);

    public async Task StartAsync()
    {
        NetworkChange.NetworkAddressChanged += OnNetwork;
        await ReadRadiosAsync();
        if (await Bus.SystemAsync() is not { } bus) return;
        try
        {
            _watch = await bus.AddMatchAsync(new MatchRule { Type = MessageType.Signal, Interface = Bus.Properties, Member = "PropertiesChanged", Path = ManagerPath }, async (Notification n) =>
            {
                if (n.IsCompletion) return;
                await ReadRadiosAsync();
                Changed?.Invoke();
            }, false);
        }
        catch (Exception ex) when (Bus.IsGone(ex)) { }
    }

    private void OnNetwork(object? sender, EventArgs e) => Changed?.Invoke();

    private async Task ReadRadiosAsync()
    {
        var bus = await Bus.SystemAsync();
        bool? wifi = null, bluetooth = null;
        if (Directory.Exists("/sys/class/net") && Directory.EnumerateDirectories("/sys/class/net").Any(d => Directory.Exists(Path.Combine(d, "wireless"))))
            wifi = (await Bus.GetAsync(bus, Manager, ManagerPath, Manager, "WirelessEnabled"))?.GetBool();
        if (await AdapterAsync() is { } adapter) bluetooth = (await Bus.GetAsync(bus, BlueZ, adapter, "org.bluez.Adapter1", "Powered"))?.GetBool();
        Radios = new(wifi, bluetooth);
    }

    internal static async Task<string?> AdapterAsync() =>
        Directory.Exists("/sys/class/bluetooth") && Directory.EnumerateDirectories("/sys/class/bluetooth").Any() ? (await Bus.ObjectsAsync(await Bus.SystemAsync(), BlueZ)).FirstOrDefault(o => o.Value.ContainsKey("org.bluez.Adapter1")).Key : null;

    public async Task<bool> SetWifiAsync(bool on)
    {
        bool ok = await Bus.SetAsync(await Bus.SystemAsync(), Manager, ManagerPath, Manager, "WirelessEnabled", VariantValue.Bool(on));
        await ReadRadiosAsync();
        return ok;
    }

    public async Task<bool> SetBluetoothAsync(bool on)
    {
        bool ok = await AdapterAsync() is { } adapter && await Bus.SetAsync(await Bus.SystemAsync(), BlueZ, adapter, "org.bluez.Adapter1", "Powered", VariantValue.Bool(on));
        await ReadRadiosAsync();
        return ok;
    }

    public static NetworkState Read()
    {
        var card = NetworkInterface.GetAllNetworkInterfaces().FirstOrDefault(n => n.OperationalStatus == OperationalStatus.Up && n.NetworkInterfaceType != NetworkInterfaceType.Loopback && HasGateway(n));
        if (card is null) return new(false, "", false, null);
        bool wifi = Directory.Exists($"/sys/class/net/{card.Name}/wireless");
        if (!wifi) return new(true, card.Name.StartsWith("e", StringComparison.Ordinal) ? "Ethernet" : card.Name, false, null);
        var now = WifiNetworks.Points().FirstOrDefault(p => p.IsConnected);
        return new(true, now?.Name ?? "Wi-Fi", true, now is null ? null : (int)Math.Ceiling(now.Signal / 20.0));
    }

    private static bool HasGateway(NetworkInterface card)
    {
        try { return card.GetIPProperties().GatewayAddresses.Count > 0; }
        catch (NetworkInformationException) { return false; }
    }

    public static bool? ReadHotspot()
    {
        if (!Tools.Has("nmcli") || !Directory.Exists("/sys/class/net") || !Directory.EnumerateDirectories("/sys/class/net").Any(d => Directory.Exists(Path.Combine(d, "wireless")))) return null;
        return (Tools.Read("nmcli", "-t", "-f", "NAME", "connection", "show", "--active") ?? "").Split('\n').Any(l => l is HotspotName or OldHotspotName or "Hotspot");
    }

    /// <summary>NetworkManager membuat sandi acaknya sendiri; terlihat di pengaturan jaringan desktop.</summary>
    public static Task<bool> SetHotspotAsync(bool on) => Task.Run(() =>
        on ? Tools.Run("nmcli", "connection", "up", HotspotName) || Tools.Run("nmcli", "device", "wifi", "hotspot", "con-name", HotspotName) : Tools.Run("nmcli", "connection", "down", HotspotName) || Tools.Run("nmcli", "connection", "down", OldHotspotName) || Tools.Run("nmcli", "connection", "down", "Hotspot"));

    public void Dispose()
    {
        NetworkChange.NetworkAddressChanged -= OnNetwork;
        _watch?.Dispose();
    }
}

public static class WifiNetworks
{
    public static (WifiAccess Access, WifiNetwork[] Networks) Read()
    {
        if (!Tools.Has("nmcli")) return (WifiAccess.NoDevice, []);
        if (!Directory.Exists("/sys/class/net") || !Directory.EnumerateDirectories("/sys/class/net").Any(d => Directory.Exists(Path.Combine(d, "wireless")))) return (WifiAccess.NoDevice, []);
        return (WifiAccess.Ready, Points());
    }

    internal static WifiNetwork[] Points() =>
        ReadList(Tools.Read("nmcli", "-t", "-f", "IN-USE,SIGNAL,SECURITY,SSID", "device", "wifi", "list", "--rescan", "no") ?? "", ReadProfiles(Tools.Read("nmcli", "-t", "-f", "NAME,TYPE", "connection", "show") ?? ""));

    private static HashSet<string> ReadProfiles(string text) => [.. text.Split('\n').Select(Fields).Where(f => f is [_, "802-11-wireless", ..]).Select(f => f[0])];

    internal static WifiNetwork[] ReadList(string text, IReadOnlySet<string> profiles) =>
        [.. text.Split('\n').Select(Fields).Where(f => f.Length == 4 && f[3].Length > 0).Select(f => new WifiNetwork(f[3], int.TryParse(f[1], out int signal) ? signal : 0, LockOf(f[2]), f[0] == "*", profiles.Contains(f[3]) ? f[3] : ""))
            // Satu nama bisa dipancarkan beberapa alat; yang tersambung atau terkuat mewakilinya.
            .GroupBy(n => n.Name).Select(g => g.OrderByDescending(n => n.IsConnected).ThenByDescending(n => n.Signal).First()).OrderByDescending(n => n.IsConnected).ThenByDescending(n => n.Signal)];

    /// <summary>nmcli memisahkan kolom dengan titik dua, dan titik dua di dalam isinya diberi garis miring terbalik.</summary>
    internal static string[] Fields(string line)
    {
        var parts = new List<string>();
        var now = new StringBuilder();
        for (int i = 0; i < line.Length; i++)
            if (line[i] == '\\' && i + 1 < line.Length) now.Append(line[++i]);
            else if (line[i] == ':') { parts.Add(now.ToString()); now.Clear(); }
            else now.Append(line[i]);
        parts.Add(now.ToString());
        return [.. parts];
    }

    private static WifiLock LockOf(string security) => security.Contains("802.1X") ? WifiLock.Other : security.Contains("WPA3") && !security.Contains("WPA2") ? WifiLock.Wpa3 : security.Contains("WPA2") ? WifiLock.Wpa2 : security.Contains("WPA1") ? WifiLock.Wpa : security.Contains("OWE") ? WifiLock.Enhanced : security is "" or "--" ? WifiLock.Open : WifiLock.Other;

    public static void Scan() => Tools.Run("nmcli", "device", "wifi", "rescan");

    public static bool Disconnect()
    {
        string? device = (Tools.Read("nmcli", "-t", "-f", "DEVICE,TYPE,STATE", "device") ?? "").Split('\n').Select(Fields).FirstOrDefault(f => f is [_, "wifi", "connected"])?[0];
        return device is not null && Tools.Run("nmcli", "device", "disconnect", device);
    }

    /// <summary>Sandinya dikirim lewat D-Bus, bukan sebagai argumen program, karena argumen bisa dibaca pengguna lain di komputer yang sama.</summary>
    public static bool Connect(WifiNetwork network, string password = "") => network.IsKnown && password.Length == 0
        ? Tools.Run("nmcli", "connection", "up", "id", network.Profile) : Task.Run(() => ConnectAsync(network, password)).GetAwaiter().GetResult();

    private static async Task<bool> ConnectAsync(WifiNetwork network, string password)
    {
        const string settings = "org.freedesktop.NetworkManager.Settings.Connection", active = "org.freedesktop.NetworkManager.Connection.Active";
        var bus = await Bus.SystemAsync();
        var made = await Bus.CallAsync(bus, Connections.Manager, Connections.ManagerPath, Connections.Manager, "AddAndActivateConnection", "a{sa{sv}}oo", (ref w) =>
        {
            var all = w.WriteDictionaryStart();
            Group(ref w, "connection", new() { ["id"] = network.Name, ["type"] = "802-11-wireless" });
            Group(ref w, "802-11-wireless", new() { ["ssid"] = VariantValue.Array(Encoding.UTF8.GetBytes(network.Name)) });
            if (network.Lock == WifiLock.Enhanced) Group(ref w, "802-11-wireless-security", new() { ["key-mgmt"] = "owe" });
            else if (network.Lock != WifiLock.Open) Group(ref w, "802-11-wireless-security", new() { ["key-mgmt"] = network.Lock == WifiLock.Wpa3 ? "sae" : "wpa-psk", ["psk"] = password });
            w.WriteDictionaryEnd(all);
            w.WriteObjectPath("/");
            w.WriteObjectPath("/");
        }, static (m, _) => { var r = m.GetBodyReader(); return new[] { r.ReadObjectPathAsString(), r.ReadObjectPathAsString() }; }, 20);
        if (made is null) return false;
        for (int i = 0; i < 80; i++)
        {
            await Task.Delay(250);
            // 2 tersambung; hilang atau 4 berarti ditolak, biasanya karena sandinya salah.
            uint? state = (await Bus.GetAsync(bus, Connections.Manager, made[1], active, "State"))?.GetUInt32();
            if (state == 2) return true;
            if (state is null or 4) break;
        }
        await Bus.SendAsync(bus, Connections.Manager, made[0], settings, "Delete");
        return false;

        static void Group(ref MessageWriter w, string name, Dictionary<string, VariantValue> values)
        {
            w.WriteDictionaryEntryStart();
            w.WriteString(name);
            w.WriteDictionary(values);
        }
    }
}

public sealed class BluetoothDevices : IDisposable
{
    private const string Device = "org.bluez.Device1", AgentPath = "/id/kcgnotch/agent";
    private CancellationTokenSource? _looking;

    public event Action? Changed;
    public bool IsSearching { get; private set; }
    public BluetoothItem[] Items { get; private set; } = [];

    public void Start()
    {
        Stop();
        var looking = _looking = new CancellationTokenSource();
        IsSearching = true;
        _ = Task.Run(() => LookAsync(looking.Token));
    }

    private async Task LookAsync(CancellationToken stop)
    {
        var bus = await Bus.SystemAsync();
        string? adapter = await Connections.AdapterAsync();
        if (adapter is not null) await Bus.SendAsync(bus, Connections.BlueZ, adapter, "org.bluez.Adapter1", "StartDiscovery");
        try
        {
            for (int i = 0; adapter is not null && !stop.IsCancellationRequested; i++)
            {
                var items = await ReadAsync();
                bool searching = i < 8; // pencariannya sendiri terus berjalan, tanda berputarnya cukup sebentar
                if (!items.SequenceEqual(Items) || searching != IsSearching) { (Items, IsSearching) = (items, searching); Changed?.Invoke(); }
                await Task.Delay(1500, stop);
            }
        }
        catch (OperationCanceledException) { }
        finally { if (adapter is not null) await Bus.SendAsync(bus, Connections.BlueZ, adapter, "org.bluez.Adapter1", "StopDiscovery"); }
        if (adapter is null) { IsSearching = false; Changed?.Invoke(); }
    }

    private static async Task<BluetoothItem[]> ReadAsync() => [.. (await Bus.ObjectsAsync(await Bus.SystemAsync(), Connections.BlueZ)).Where(o => o.Value.ContainsKey(Device)).Select(o => Describe(o.Key, o.Value[Device])).Where(i => i.Name.Length > 0)];

    private static BluetoothItem Describe(string path, Dictionary<string, VariantValue> v)
    {
        bool On(string key) => v.TryGetValue(key, out var value) && value.GetBool();
        string Text(string key) => v.TryGetValue(key, out var value) ? value.GetString() : "";
        return new(path, Text("Name"), On("Paired"), On("Connected"), !On("Paired"), Text("Icon").StartsWith("audio", StringComparison.Ordinal));
    }

    public void Stop()
    {
        _looking?.Cancel();
        (_looking, IsSearching) = (null, false);
    }

    public async Task<bool> PairAsync(string id, Func<string, bool, Task<bool>> ask)
    {
        if (await Bus.SystemAsync() is not { } bus) return false;
        var agent = new Agent(AgentPath, ask);
        try
        {
            bus.AddMethodHandler(agent);
            await Bus.SendAsync(bus, Connections.BlueZ, "/org/bluez", "org.bluez.AgentManager1", "RegisterAgent", "os", (ref w) => { w.WriteObjectPath(AgentPath); w.WriteString("DisplayYesNo"); });
            if (!await Bus.SendAsync(bus, Connections.BlueZ, id, Device, "Pair", seconds: 60)) return false;
            await Bus.SetAsync(bus, Connections.BlueZ, id, Device, "Trusted", VariantValue.Bool(true)); // supaya menyambung sendiri lain kali
            await Bus.SendAsync(bus, Connections.BlueZ, id, Device, "Connect", seconds: 20);
            return true;
        }
        finally
        {
            await Bus.SendAsync(bus, Connections.BlueZ, "/org/bluez", "org.bluez.AgentManager1", "UnregisterAgent", "o", (ref w) => w.WriteObjectPath(AgentPath));
            bus.RemoveMethodHandler(AgentPath);
        }
    }

    public async Task<bool> ConnectAsync(BluetoothItem item, bool on) => await Bus.SendAsync(await Bus.SystemAsync(), Connections.BlueZ, item.Id, Device, on ? "Connect" : "Disconnect", seconds: 20);
    public void Dispose() => Stop();

    /// <summary>Menjawab pertanyaan BlueZ saat menyandingkan. Yang tidak dikenal ditolak.</summary>
    private sealed class Agent(string path, Func<string, bool, Task<bool>> ask) : IPathMethodHandler
    {
        public string Path => path;
        public bool HandlesChildPaths => false;

        public async ValueTask HandleMethodAsync(MethodContext context)
        {
            string member = context.Request.MemberAsString ?? "";
            if (member == "RequestConfirmation")
            {
                string code = Code(context);
                if (await ask(code, true)) Accept(context); else context.ReplyError("org.bluez.Error.Rejected", "");
            }
            else if (member == "DisplayPasskey") { _ = ask(Code(context), false); Accept(context); }
            else if (member == "DisplayPinCode") { _ = ask(Pin(context), false); Accept(context); }
            else if (member is "Release" or "Cancel" or "RequestAuthorization") Accept(context);
            else context.ReplyError("org.bluez.Error.Rejected", "");
        }

        private static string Code(MethodContext c) { var r = c.Request.GetBodyReader(); r.ReadObjectPathAsString(); return r.ReadUInt32().ToString("000000", System.Globalization.CultureInfo.InvariantCulture); }
        private static string Pin(MethodContext c) { var r = c.Request.GetBodyReader(); r.ReadObjectPathAsString(); return r.ReadString(); }
        private static void Accept(MethodContext c) { using var w = c.CreateReplyWriter(null); c.Reply(w.CreateMessage()); }
    }
}

/// <summary>Kecepatan internet dalam byte per detik, dari penghitung kartu jaringan yang sedang dipakai.</summary>
public sealed class NetworkSpeed : IDisposable
{
    private NetworkInterface? _card;
    private (long Down, long Up)? _last;
    private long _at;
    private volatile bool _stale = true;

    public NetworkSpeed() => NetworkChange.NetworkAddressChanged += OnChanged;

    public (double Down, double Up)? Sample()
    {
        try
        {
            if (_stale)
            {
                (_stale, _last) = (false, null);
                _card = NetworkInterface.GetAllNetworkInterfaces().FirstOrDefault(n => n.OperationalStatus == OperationalStatus.Up && n.NetworkInterfaceType != NetworkInterfaceType.Loopback && n.GetIPProperties().GatewayAddresses.Count > 0);
            }
            if (_card is null) return null;
            var stats = _card.GetIPStatistics();
            var now = (Down: stats.BytesReceived, Up: stats.BytesSent);
            double seconds = System.Diagnostics.Stopwatch.GetElapsedTime(_at).TotalSeconds;
            var before = _last;
            (_last, _at) = (now, System.Diagnostics.Stopwatch.GetTimestamp());
            return before is { } b && seconds > 0.2 ? (Math.Max(0, now.Down - b.Down) / seconds, Math.Max(0, now.Up - b.Up) / seconds) : null;
        }
        catch (NetworkInformationException) { _stale = true; return null; }
    }

    private void OnChanged(object? sender, EventArgs e) => _stale = true;
    public void Dispose() => NetworkChange.NetworkAddressChanged -= OnChanged;
}
