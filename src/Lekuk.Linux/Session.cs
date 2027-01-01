using System.Collections.Concurrent;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;
using Tmds.DBus.Protocol;

namespace Lekuk.Platform;

/// <summary>Notifikasi aplikasi lain, didengar dari bus sesi pengguna. Isinya hanya disimpan di memori selama KCG Notch berjalan.</summary>
public static class Notifications
{
    private const string Face = "org.freedesktop.Notifications";
    private const int Most = 60;
    private static readonly object Gate = new();
    private static readonly List<WindowsNotification> List = [];
    private static uint _changes, _next;
    private static DBusConnection? _monitor;
    private static bool _refused;

    public static (uint Changes, uint Frames)? ChangeStamp() { lock (Gate) return _monitor is null ? null : (_changes, 0); }
    public static bool IsAllowed => _monitor is not null || !_refused && DBusAddress.Session is not null;

    public static async Task<bool> RequestAsync()
    {
        if (_monitor is not null) return true;
        if (!OperatingSystem.IsLinux() || DBusAddress.Session is not { } address) return false;
        var bus = new DBusConnection(address);
        try
        {
            await bus.ConnectAsync();
            await bus.BecomeMonitorAsync((error, message) =>
            {
                if (error is not null) { lock (Gate) _monitor = null; return; }
                using (message) if (message.Message.MemberAsString == "Notify" && message.Message.InterfaceAsString == Face) Add(message.Message);
            }, [new MatchRule { Type = MessageType.MethodCall, Interface = Face, Member = "Notify" }]);
            _monitor = bus;
            return true;
        }
        catch (Exception ex) when (Bus.IsGone(ex)) { bus.Dispose(); _refused = true; return false; }
    }

    private static void Add(Message message)
    {
        try
        {
            var r = message.GetBodyReader();
            string app = r.ReadString();
            r.ReadUInt32();
            r.ReadString();
            string title = r.ReadString(), body = r.ReadString();
            r.ReadArrayOfString();
            var hints = r.ReadDictionaryOfStringToVariantValue();
            // Yang sementara, misalnya tampilan volume, bukan notifikasi untuk dibaca lagi.
            if (hints.TryGetValue("transient", out var passing) && passing.Type == VariantValueType.Bool && passing.GetBool()) return;
            string id = hints.TryGetValue("desktop-entry", out var entry) && entry.Type == VariantValueType.String ? entry.GetString() + ".desktop" : DesktopFiles.IdOf([app], "");
            if (app == "KCG Notch") return;
            lock (Gate)
            {
                List.Insert(0, new(++_next, DesktopFiles.Get(id)?.Name ?? app, id, Plain(title), Plain(body), DateTimeOffset.Now));
                if (List.Count > Most) List.RemoveAt(Most);
                _changes++;
            }
        }
        catch (Exception ex) when (ex is DBusExceptionBase or InvalidOperationException or FormatException or IndexOutOfRangeException) { } // aplikasi lain mengirim bentuk yang salah
    }

    /// <summary>Isi notifikasi Linux boleh memuat tanda HTML sederhana.</summary>
    internal static string Plain(string text) => System.Net.WebUtility.HtmlDecode(System.Text.RegularExpressions.Regex.Replace(text, @"</?(b|i|u|a|img|br|p|span)\b[^>]*>", "", System.Text.RegularExpressions.RegexOptions.IgnoreCase)).Trim();

    public static async Task<IReadOnlyList<WindowsNotification>?> ReadAsync()
    {
        if (!await RequestAsync()) return null;
        lock (Gate) return [.. List];
    }

    public static void Remove(uint id) { lock (Gate) if (List.RemoveAll(n => n.Id == id) > 0) _changes++; }

    /// <summary>Menampilkan notifikasi desktop milik KCG Notch.</summary>
    public static async Task ShowAsync(string title, string body) =>
        await Bus.SendAsync(await Bus.SessionAsync(), Face, "/org/freedesktop/Notifications", Face, "Notify", "susssasa{sv}i", (ref w) =>
        {
            w.WriteString("KCG Notch");
            w.WriteUInt32(0);
            w.WriteString("kcgnotch");
            w.WriteString(title);
            w.WriteString(body);
            w.WriteArray(Array.Empty<string>());
            w.WriteDictionary(new Dictionary<string, VariantValue> { ["desktop-entry"] = "kcgnotch" });
            w.WriteInt32(-1);
        });
}

/// <summary>Kunci rahasia di Secret Service (GNOME Keyring atau KWallet). Tidak pernah ditulis ke berkas biasa.</summary>
public sealed class Secrets(string scope)
{
    private const string Service = "org.freedesktop.secrets", Root = "/org/freedesktop/secrets", Face = "org.freedesktop.Secret.Service", Item = "org.freedesktop.Secret.Item";
    private static readonly SemaphoreSlim Turn = new(1);
    private static string? _session;

    private static readonly ConcurrentDictionary<(string, string), string?> Known = new();
    private static int _unlocking;

    /// <summary>Ditanyakan berkali-kali oleh tampilannya, jadi jawabannya diingat selama KCG Notch berjalan.</summary>
    public string? Read(string name)
    {
        if (Known.TryGetValue((scope, name), out string? known)) return known;
        var (sure, value) = Wait(() => ReadAsync(name), TimeSpan.FromSeconds(4));
        if (sure) Known[(scope, name)] = value;
        return value;
    }

    public bool Write(string name, string value)
    {
        if (!Wait(() => WriteAsync(name, value), TimeSpan.FromMinutes(2))) return false;
        Known[(scope, name)] = value;
        return true;
    }

    public bool Delete(string name)
    {
        Known.TryRemove((scope, name), out _);
        return Wait(() => DeleteAsync(name), TimeSpan.FromSeconds(10));
    }

    public void DeleteAll()
    {
        foreach (var key in Known.Keys.Where(k => k.Item1 == scope)) Known.TryRemove(key, out _);
        Wait(() => DeleteAsync(null), TimeSpan.FromSeconds(10));
    }

    // Pemanggilnya sama dengan versi Windows, yang menunggu di tempat; di sini paling lama selama batasnya.
    private static T? Wait<T>(Func<Task<T>> work, TimeSpan most)
    {
        var task = Task.Run(work);
        try { return task.Wait(most) ? task.Result : default; }
        catch (AggregateException ex) when (ex.InnerException is { } inner && Bus.IsGone(inner)) { return default; }
    }

    private Dictionary<string, string> Labels(string? name)
    {
        // Nama lama dipertahankan: dengan inilah kunci yang sudah tersimpan dicari.
        var labels = new Dictionary<string, string> { ["application"] = "hanzdeck", ["scope"] = scope };
        if (name is not null) labels["name"] = name;
        return labels;
    }

    private static void Write(ref MessageWriter w, Dictionary<string, string> labels)
    {
        var start = w.WriteDictionaryStart();
        foreach (var (key, value) in labels) { w.WriteDictionaryEntryStart(); w.WriteString(key); w.WriteString(value); }
        w.WriteDictionaryEnd(start);
    }

    private static async Task<(DBusConnection Bus, string Session)?> OpenAsync()
    {
        if (await Bus.SessionAsync() is not { } bus) return null;
        await Turn.WaitAsync();
        try
        {
            // "plain" dikirim lewat soket milik pengguna ini saja, sama seperti yang dipakai banyak aplikasi desktop.
            _session ??= await Bus.CallAsync(bus, Service, Root, Face, "OpenSession", "sv", (ref w) => { w.WriteString("plain"); w.WriteVariantString(""); }, static (m, _) => { var r = m.GetBodyReader(); r.ReadVariantValue(); return r.ReadObjectPathAsString(); }, 20);
            return _session is null ? null : (bus, _session);
        }
        finally { Turn.Release(); }
    }

    /// <param name="ask">Boleh menunggu pengguna membuka gantungan kuncinya. Bila tidak, permintaannya tetap muncul, tetapi jawabannya baru dipakai pada pembacaan berikutnya.</param>
    /// <returns>Null bila kuncinya masih terkunci.</returns>
    private async Task<string[]?> FindAsync(DBusConnection bus, string? name, bool ask)
    {
        var labels = Labels(name);
        var found = await Bus.CallAsync(bus, Service, Root, Face, "SearchItems", "a{ss}", (ref w) => Write(ref w, labels), static (m, _) => { var r = m.GetBodyReader(); return (Open: r.ReadArrayOfObjectPath(), Locked: r.ReadArrayOfObjectPath()); });
        string[] open = [.. (found.Open ?? []).Select(p => p.ToString())], locked = [.. (found.Locked ?? []).Select(p => p.ToString())];
        if (locked.Length == 0) return open;
        if (ask) return await UnlockAsync(bus, locked) ? [.. open, .. locked] : open;
        if (open.Length > 0) return open;
        if (Interlocked.Exchange(ref _unlocking, 1) == 0) _ = UnlockAsync(bus, locked); // sekali saja selama KCG Notch berjalan
        return null;
    }

    /// <summary>Desktop menampilkan permintaan sandinya sendiri bila gantungan kuncinya terkunci.</summary>
    private static async Task<bool> UnlockAsync(DBusConnection bus, params string[] paths)
    {
        string? prompt = await Bus.CallAsync(bus, Service, Root, Face, "Unlock", "ao", (ref w) => w.WriteArray(paths.Select(p => new ObjectPath(p)).ToArray()), static (m, _) => { var r = m.GetBodyReader(); r.ReadArrayOfObjectPath(); return r.ReadObjectPathAsString(); });
        return prompt is not null && await PromptAsync(bus, prompt);
    }

    private static async Task<bool> PromptAsync(DBusConnection bus, string prompt)
    {
        if (prompt == "/") return true;
        var done = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        using var watch = await bus.AddMatchAsync(new MatchRule { Type = MessageType.Signal, Path = prompt, Interface = "org.freedesktop.Secret.Prompt", Member = "Completed" }, static (m, _) => m.GetBodyReader().ReadBool(),
            (Notification<bool> n) => done.TrySetResult(!n.IsCompletion && !n.Value), false, ObserverFlags.EmitOnConnectionClosed);
        if (!await Bus.SendAsync(bus, Service, prompt, "org.freedesktop.Secret.Prompt", "Prompt", "s", (ref w) => w.WriteString(""))) return false;
        return await Task.WhenAny(done.Task, Task.Delay(TimeSpan.FromMinutes(2))) == done.Task && done.Task.Result;
    }

    /// <returns>Sure salah berarti belum bisa ditanyakan, jadi tidak boleh diingat sebagai kosong.</returns>
    private async Task<(bool Sure, string? Value)> ReadAsync(string name)
    {
        if (await Bus.SessionAsync() is null) return (true, null);
        if (await OpenAsync() is not var (bus, session)) return (false, null);
        if (await FindAsync(bus, name, false) is not { } found) return (false, null);
        if (found.FirstOrDefault() is not { } item) return (true, null);
        string? value = await Bus.CallAsync(bus, Service, item, Item, "GetSecret", "o", (ref w) => w.WriteObjectPath(session), static (m, _) =>
        {
            var r = m.GetBodyReader();
            r.AlignStruct();
            r.ReadObjectPathAsString();
            r.ReadArrayOfByte();
            return Encoding.UTF8.GetString(r.ReadArrayOfByte());
        });
        return (value is not null, value);
    }

    private async Task<bool> WriteAsync(string name, string value)
    {
        if (await OpenAsync() is not var (bus, session)) return false;
        string? collection = await Bus.CallAsync(bus, Service, Root, Face, "ReadAlias", "s", (ref w) => w.WriteString("default"), static (m, _) => m.GetBodyReader().ReadObjectPathAsString());
        if (collection is null or "/") return false;
        await UnlockAsync(bus, collection);
        var labels = Labels(name);
        string? prompt = await Bus.CallAsync(bus, Service, collection, "org.freedesktop.Secret.Collection", "CreateItem", "a{sv}(oayays)b", (ref w) =>
        {
            var start = w.WriteDictionaryStart();
            w.WriteDictionaryEntryStart(); w.WriteString(Item + ".Label"); w.WriteVariantString("KCG Notch: " + name);
            w.WriteDictionaryEntryStart(); w.WriteString(Item + ".Attributes"); w.WriteVariant(new Dict<string, string>(labels).AsVariantValue());
            w.WriteDictionaryEnd(start);
            w.WriteStructureStart();
            w.WriteObjectPath(session);
            w.WriteArray(Array.Empty<byte>());
            w.WriteArray(Encoding.UTF8.GetBytes(value));
            w.WriteString("text/plain; charset=utf8");
            w.WriteBool(true); // menggantikan yang lama
        }, static (m, _) => { var r = m.GetBodyReader(); r.ReadObjectPathAsString(); return r.ReadObjectPathAsString(); });
        return prompt is not null && await PromptAsync(bus, prompt);
    }

    private async Task<bool> DeleteAsync(string? name)
    {
        if (await OpenAsync() is not var (bus, _)) return false;
        bool all = true;
        foreach (string item in (await FindAsync(bus, name, true) ?? [])) all &= await Bus.SendAsync(bus, Service, item, Item, "Delete");
        return all;
    }
}

public static class PowerActions
{
    public static void Lock() { if (!Tools.Run("loginctl", "lock-session")) Tools.Run("xdg-screensaver", "lock"); }
    public static void Sleep() => Tools.Run("systemctl", "suspend");
    public static void SignOut()
    {
        if (Desktop.Name == "gnome" && Tools.Find("gnome-session-quit") is { } gnome) Tools.Launch(gnome, ["--logout"]);
        else if (Desktop.Name == "kde" && Tools.Run("qdbus", "org.kde.Shutdown", "/Shutdown", "logout")) { }
        else if (Desktop.Name == "xfce" && Tools.Find("xfce4-session-logout") is { } xfce) Tools.Launch(xfce, ["--logout"]);
        else Tools.Run("loginctl", "terminate-session", Environment.GetEnvironmentVariable("XDG_SESSION_ID") ?? "self");
    }
    public static void Restart() => Tools.Run("systemctl", "reboot");
    public static void ShutDown() => Tools.Run("systemctl", "poweroff");
}

public static class PowerInfo
{
    private static readonly Linux.SystemReader Reader = new();
    public static Core.PowerState Read() => Reader.Power();
}

public static class ProcessExit { public static void Now(int code) => Environment.Exit(code); }

/// <summary>Menjalankan KCG Notch saat pengguna masuk, lewat folder autostart standar.</summary>
public static class Startup
{
    private static string FileOf => Path.Combine(Environment.GetEnvironmentVariable("XDG_CONFIG_HOME") is { Length: > 0 } own ? own : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".config"), "autostart", "kcgnotch.desktop");

    public static bool IsOn(string name, string program)
    {
        try { return File.Exists(FileOf) && File.ReadAllText(FileOf) is var text && !text.Contains("Hidden=true") && !text.Contains("X-GNOME-Autostart-enabled=false"); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return false; }
    }

    public static void Move(string name, string oldProgram, string command) { }

    public static bool Set(string name, string command, bool on)
    {
        try
        {
            if (!on) { File.Delete(FileOf); return true; }
            Directory.CreateDirectory(Path.GetDirectoryName(FileOf)!);
            File.WriteAllText(FileOf, $"[Desktop Entry]\nType=Application\nName=KCG Notch\nExec={command}\nIcon=kcgnotch\nX-GNOME-Autostart-enabled=true\n");
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return false; }
    }
}

public static class WindowsUser
{
    /// <summary>Negara dari zona waktunya, karena bahasa desktop Linux sering dibiarkan en_US.</summary>
    public static string Country()
    {
        try
        {
            string zone = File.ResolveLinkTarget("/etc/localtime", false)?.FullName ?? "";
            if (File.Exists("/usr/share/zoneinfo/zone.tab") && File.ReadLines("/usr/share/zoneinfo/zone.tab").Select(l => l.Split('\t')).FirstOrDefault(p => p.Length > 2 && !p[0].StartsWith('#') && zone.EndsWith("/" + p[2], StringComparison.Ordinal)) is { } row) return row[0];
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        return RegionInfo.CurrentRegion.TwoLetterISORegionName;
    }

    public static async Task<(string Name, byte[]? Picture)> ReadAsync()
    {
        string name = Environment.UserName;
        try
        {
            if (File.Exists("/etc/passwd") && File.ReadLines("/etc/passwd").Select(l => l.Split(':')).FirstOrDefault(p => p.Length > 4 && p[0] == name) is { } row && row[4].Split(',')[0] is { Length: > 0 } full) name = full;
            string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            foreach (string file in new[] { Path.Combine(home, ".face"), "/var/lib/AccountsService/icons/" + Environment.UserName })
                if (File.Exists(file) && new FileInfo(file).Length < 8 << 20) return (name, await File.ReadAllBytesAsync(file));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        return (name, null);
    }

    public static Task<string> StartLayoutAsync(string folder) => Task.FromResult("");
}

public static class WindowsTheme
{
    private static (long At, bool Light)? _read;

    public static bool AppsUseLight()
    {
        if (_read is { } known && Environment.TickCount64 - known.At < 1500) return known.Light;
        bool light = Read();
        _read = (Environment.TickCount64, light);
        return light;
    }

    private static bool Read()
    {
        if (!OperatingSystem.IsLinux()) return false;
        // Portal menjawab untuk semua desktop: 1 gelap, 2 terang, 0 tidak memilih.
        string? answer = Tools.Read("dbus-send", "--session", "--print-reply=literal", "--reply-timeout=800", "--dest=org.freedesktop.portal.Desktop", "/org/freedesktop/portal/desktop", "org.freedesktop.portal.Settings.Read", "string:org.freedesktop.appearance", "string:color-scheme");
        if (answer is not null && answer.Contains("uint32 1")) return false;
        if (answer is not null && answer.Contains("uint32 2")) return true;
        return !(Tools.Read("gsettings", "get", "org.gnome.desktop.interface", "gtk-theme") ?? "").Contains("dark", StringComparison.OrdinalIgnoreCase);
    }

    public static void SetLight(bool light)
    {
        if (Desktop.Name == "kde") Tools.Run("plasma-apply-colorscheme", light ? "BreezeLight" : "BreezeDark");
        else Tools.Run("gsettings", "set", "org.gnome.desktop.interface", "color-scheme", light ? "prefer-light" : "prefer-dark");
        _read = (Environment.TickCount64, light);
    }

    public static bool TaskbarIsLight() => Desktop.Name != "gnome" && AppsUseLight(); // panel GNOME selalu gelap
}

public static class DesktopWallpaper
{
    public const int Fill = 4;
    private const string Gnome = "org.gnome.desktop.background";

    public static IReadOnlyList<MonitorWallpaper> Read()
    {
        string path = Current(), primary = DisplayInfo.Primary().Device;
        return [.. DisplayInfo.All().Select(m => new MonitorWallpaper(m.Device, path, m.Width, m.Height, m.Device == primary, m.Left, m.Top))];
    }

    private static string Current()
    {
        string? found = Desktop.Name switch
        {
            "kde" => KdeCurrent(),
            "xfce" => Tools.Read("xfconf-query", "-c", "xfce4-desktop", "-l")?.Split('\n').FirstOrDefault(l => l.EndsWith("/last-image", StringComparison.Ordinal)) is { } key ? Tools.Read("xfconf-query", "-c", "xfce4-desktop", "-p", key.Trim()) : null,
            "cinnamon" => Tools.Read("gsettings", "get", "org.cinnamon.desktop.background", "picture-uri"),
            "mate" => Tools.Read("gsettings", "get", "org.mate.background", "picture-filename"),
            _ => Tools.Read("gsettings", "get", Gnome, WindowsTheme.AppsUseLight() ? "picture-uri" : "picture-uri-dark"),
        };
        string text = (found ?? "").Trim().Trim('\'');
        if (Uri.TryCreate(text, UriKind.Absolute, out var uri) && uri.IsFile) text = uri.LocalPath;
        return File.Exists(text) ? text : "";
    }

    private static string? KdeCurrent()
    {
        string file = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".config/plasma-org.kde.plasma.desktop-appletsrc");
        try { return File.Exists(file) ? File.ReadLines(file).LastOrDefault(l => l.StartsWith("Image=", StringComparison.Ordinal))?[6..] : null; }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return null; }
    }

    /// <summary>Sebagian besar desktop Linux memakai satu gambar untuk semua monitor.</summary>
    public static bool Set(string? monitor, string path)
    {
        string uri = new Uri(path).AbsoluteUri;
        switch (Desktop.Name)
        {
            case "kde": return Tools.Run("plasma-apply-wallpaperimage", path);
            case "xfce":
                bool any = false;
                foreach (string key in (Tools.Read("xfconf-query", "-c", "xfce4-desktop", "-l") ?? "").Split('\n').Where(l => l.EndsWith("/last-image", StringComparison.Ordinal))) any |= Tools.Run("xfconf-query", "-c", "xfce4-desktop", "-p", key.Trim(), "-s", path);
                return any;
            case "cinnamon": return Tools.Run("gsettings", "set", "org.cinnamon.desktop.background", "picture-uri", uri);
            case "mate": return Tools.Run("gsettings", "set", "org.mate.background", "picture-filename", path);
            default:
                Tools.Run("gsettings", "set", Gnome, "picture-uri-dark", uri);
                return Tools.Run("gsettings", "set", Gnome, "picture-uri", uri);
        }
    }

    public static int Position { get => Fill; set { if (Desktop.Name is "gnome" or "") Tools.Run("gsettings", "set", Gnome, "picture-options", "zoom"); } }

    public static (byte R, byte G, byte B) Background
    {
        get
        {
            string text = (Tools.Read("gsettings", "get", Gnome, "primary-color") ?? "").Trim().Trim('\'').TrimStart('#');
            return text.Length == 6 && int.TryParse(text, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out int c) ? ((byte)(c >> 16), (byte)(c >> 8), (byte)c) : ((byte)0x2E, (byte)0x34, (byte)0x36);
        }
    }

    public static bool IsManagedByWindows() => false;
    /// <summary>Riwayat wallpaper hanya ada di Windows.</summary>
    public static string[] Recent { get => []; set { } }
}

public static class IdleTime
{
    public static TimeSpan Read()
    {
        if (!X11.IsReady) return TimeSpan.Zero;
        try
        {
            lock (X11.Lock)
            {
                nint info = X11.XScreenSaverAllocInfo();
                if (info == 0) return TimeSpan.Zero;
                bool ok = X11.XScreenSaverQueryInfo(X11.Display, X11.Root, info) != 0;
                long idle = ok ? (long)Marshal.PtrToStructure<X11.Idle>(info).Since : 0;
                _ = X11.XFree(info);
                return TimeSpan.FromMilliseconds(idle);
            }
        }
        catch (Exception ex) when (ex is DllNotFoundException or EntryPointNotFoundException) { return TimeSpan.Zero; }
    }

    /// <summary>Ada aplikasi yang meminta layar tetap menyala, misalnya pemutar video.</summary>
    public static bool IsScreenInUse() => DisplayInfo.IsForegroundFullscreen() || (Tools.Read("gdbus", "call", "--session", "--timeout", "1", "--dest", "org.gnome.SessionManager", "--object-path", "/org/gnome/SessionManager", "--method", "org.gnome.SessionManager.IsInhibited", "8") ?? "").Contains("true");
}

public static class InputLanguages
{
    private static (long At, string[] Layouts)? _read;

    private static string[] Layouts()
    {
        if (_read is { } known && Environment.TickCount64 - known.At < 10_000) return known.Layouts;
        string[] found = [.. (Tools.Read("setxkbmap", "-query") ?? "").Split('\n').FirstOrDefault(l => l.StartsWith("layout:", StringComparison.Ordinal))?[7..].Trim().Split(',') ?? []];
        _read = (Environment.TickCount64, found);
        return found;
    }

    public static InputLanguage[] All() => [.. Layouts().Select((l, i) => new InputLanguage(i + 1, NameOf(l), l.ToUpperInvariant()[..Math.Min(2, l.Length)]))];
    public static int Count => Layouts().Length;

    public static InputLanguage? Current(nint window)
    {
        if (!X11.IsReady) return null;
        int group;
        lock (X11.Lock) group = X11.XkbGetState(X11.Display, 0x100, out var state) == 0 ? state.Group : 0;
        return All().ElementAtOrDefault(group);
    }

    public static void Use(nint window, nint layout) { if (X11.IsReady) lock (X11.Lock) { _ = X11.XkbLockGroup(X11.Display, 0x100, (uint)layout - 1); _ = X11.XFlush(X11.Display); } }

    // Kode susunan memakai kode negara, misalnya "us" atau "ara".
    private static string NameOf(string layout)
    {
        try { return layout == "ara" ? CultureInfo.GetCultureInfo("ar").DisplayName : new RegionInfo(layout.ToUpperInvariant()).DisplayName; }
        catch (ArgumentException) { return layout; }
    }
}

public static class ProjectScreen
{
    private static (string Name, bool On, bool Primary)[] Outputs() => [.. (Tools.Read("xrandr", "--query") ?? "").Split('\n').Where(l => l.Contains(" connected")).Select(l => (l.Split(' ')[0], System.Text.RegularExpressions.Regex.IsMatch(l, @"\d+x\d+\+"), l.Contains(" primary")))];

    public static bool Set(ProjectMode mode)
    {
        var all = Outputs();
        if (all.Length == 0 || all.Length < 2 && mode != ProjectMode.ThisOnly) return false;
        string first = all.OrderByDescending(o => o.Name.StartsWith("eDP", StringComparison.Ordinal)).ThenByDescending(o => o.Primary).First().Name;
        string[] others = [.. all.Select(o => o.Name).Where(n => n != first)];
        var arguments = new List<string> { "--output", first };
        arguments.AddRange(mode == ProjectMode.SecondOnly ? ["--off"] : new[] { "--auto", "--primary" });
        string last = first;
        foreach (string other in others)
        {
            arguments.AddRange(["--output", other]);
            arguments.AddRange(mode switch { ProjectMode.ThisOnly => ["--off"], ProjectMode.Duplicate => ["--auto", "--same-as", first], ProjectMode.Extend => ["--auto", "--right-of", last], _ => new[] { "--auto" } });
            last = other;
        }
        return Tools.Run("xrandr", [.. arguments]);
    }

    public static ProjectMode? Read()
    {
        var all = Outputs();
        if (all.Length == 0) return null;
        if (all.Count(o => o.On) > 1) return DisplayInfo.All().Count > 1 ? ProjectMode.Extend : ProjectMode.Duplicate;
        return all.OrderByDescending(o => o.Name.StartsWith("eDP", StringComparison.Ordinal)).First().On ? ProjectMode.ThisOnly : ProjectMode.SecondOnly;
    }
}

/// <summary>Lokasi lewat GeoClue; desktopnya yang menanyakan izin.</summary>
public static class LocationReader
{
    public static async Task<(double Latitude, double Longitude, double Elevation)?> ReadAsync()
    {
        const string service = "org.freedesktop.GeoClue2", client = service + ".Client";
        var bus = await Bus.SystemAsync();
        string? path = await Bus.CallAsync(bus, service, "/org/freedesktop/GeoClue2/Manager", service + ".Manager", "GetClient", null, null, static (m, _) => m.GetBodyReader().ReadObjectPathAsString());
        if (path is null) return null;
        await Bus.SetAsync(bus, service, path, client, "DesktopId", "kcgnotch");
        await Bus.SetAsync(bus, service, path, client, "RequestedAccuracyLevel", VariantValue.UInt32(4)); // setingkat kota
        if (!await Bus.SendAsync(bus, service, path, client, "Start", seconds: 30)) return null;
        try
        {
            for (int i = 0; i < 40; i++)
            {
                await Task.Delay(500);
                if ((await Bus.GetAsync(bus, service, path, client, "Location"))?.GetObjectPathAsString() is not { } place || place == "/") continue;
                double? At(VariantValue? v) => v?.GetDouble();
                if (At(await Bus.GetAsync(bus, service, place, service + ".Location", "Latitude")) is { } latitude && At(await Bus.GetAsync(bus, service, place, service + ".Location", "Longitude")) is { } longitude)
                    return (latitude, longitude, At(await Bus.GetAsync(bus, service, place, service + ".Location", "Altitude")) is { } height and > -500 ? height : 0);
            }
            return null;
        }
        finally { await Bus.SendAsync(bus, service, path, client, "Stop"); }
    }
}
