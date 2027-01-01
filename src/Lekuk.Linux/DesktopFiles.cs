using System.Collections.Concurrent;
using System.Globalization;
using System.Text;

namespace Lekuk.Platform;

/// <param name="Id">Nama berkasnya, misalnya firefox.desktop.</param>
internal sealed record DesktopFile(string Id, string File, string Name, string Exec, string Icon, bool Hidden, bool Terminal, string Class, string Folder);

/// <summary>Daftar aplikasi menurut standar desktop Linux (berkas .desktop).</summary>
internal static class DesktopFiles
{
    private static (long At, Dictionary<string, DesktopFile> All)? _read;
    private static readonly ConcurrentDictionary<(string, string), string> Ids = new();

    internal static IEnumerable<string> DataFolders()
    {
        string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        yield return Environment.GetEnvironmentVariable("XDG_DATA_HOME") is { Length: > 0 } own ? own : Path.Combine(home, ".local/share");
        foreach (string folder in (Environment.GetEnvironmentVariable("XDG_DATA_DIRS") is { Length: > 0 } shared ? shared : "/usr/local/share:/usr/share").Split(':', StringSplitOptions.RemoveEmptyEntries)) yield return folder;
        yield return Path.Combine(home, ".local/share/flatpak/exports/share");
        yield return "/var/lib/flatpak/exports/share";
        yield return "/var/lib/snapd/desktop";
    }

    internal static Dictionary<string, DesktopFile> All()
    {
        if (_read is { } known && Environment.TickCount64 - known.At < 30_000) return known.All;
        var found = new Dictionary<string, DesktopFile>(StringComparer.Ordinal);
        foreach (string folder in DataFolders().Select(d => Path.Combine(d, "applications")).Distinct())
        {
            if (!Directory.Exists(folder)) continue;
            try
            {
                foreach (string file in Directory.EnumerateFiles(folder, "*.desktop", new EnumerationOptions { RecurseSubdirectories = true, MaxRecursionDepth = 3, IgnoreInaccessible = true }))
                {
                    // Milik pengguna lebih dulu, jadi menimpa milik sistem yang namanya sama.
                    string id = Path.GetRelativePath(folder, file).Replace('/', '-').Replace('\\', '-');
                    if (!found.ContainsKey(id) && Parse(id, file) is { } app) found[id] = app;
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        }
        _read = (Environment.TickCount64, found);
        Ids.Clear();
        return found;
    }

    internal static DesktopFile? Parse(string id, string file)
    {
        try { return Parse(id, file, File.ReadLines(file), CultureInfo.CurrentUICulture); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return null; }
    }

    internal static DesktopFile? Parse(string id, string file, IEnumerable<string> lines, CultureInfo culture)
    {
        var values = new Dictionary<string, string>();
        bool inside = false;
        foreach (string raw in lines)
        {
            string line = raw.Trim();
            if (line.StartsWith('[')) { if (inside) break; inside = line == "[Desktop Entry]"; continue; }
            if (!inside || line.StartsWith('#') || line.IndexOf('=') is not (> 0 and var at)) continue;
            values.TryAdd(line[..at].TrimEnd(), Unescape(line[(at + 1)..].TrimStart()));
        }
        if (values.GetValueOrDefault("Type", "Application") != "Application") return null;
        string language = culture.TwoLetterISOLanguageName, name = values.GetValueOrDefault($"Name[{culture.Name.Replace('-', '_')}]") ?? values.GetValueOrDefault($"Name[{language}]") ?? values.GetValueOrDefault("Name", "");
        if (name.Length == 0) return null;
        bool On(string key) => values.GetValueOrDefault(key) == "true";
        return new(id, file, name, values.GetValueOrDefault("Exec", ""), values.GetValueOrDefault("Icon", ""), On("NoDisplay") || On("Hidden"), On("Terminal"), values.GetValueOrDefault("StartupWMClass", ""), values.GetValueOrDefault("Path", ""));
    }

    private static string Unescape(string text) => text.Contains('\\') ? text.Replace(@"\s", " ").Replace(@"\n", "\n").Replace(@"\t", "\t").Replace(@"\\", @"\") : text;

    /// <summary>Memecah baris Exec menurut aturan kutipnya, lalu mengisi kode seperti %F.</summary>
    internal static List<string> Command(DesktopFile app, IReadOnlyList<string> files)
    {
        var parts = new List<string>();
        var now = new StringBuilder();
        bool quoted = false, any = false;
        for (int i = 0; i < app.Exec.Length; i++)
        {
            char c = app.Exec[i];
            if (quoted && c == '\\' && i + 1 < app.Exec.Length) { now.Append(app.Exec[++i]); continue; }
            if (c == '"') { quoted = !quoted; any = true; continue; }
            if (c == ' ' && !quoted) { if (now.Length > 0 || any) parts.Add(now.ToString()); now.Clear(); any = false; continue; }
            now.Append(c);
        }
        if (now.Length > 0 || any) parts.Add(now.ToString());
        var made = new List<string>();
        foreach (string part in parts)
            switch (part)
            {
                case "%f" or "%u": if (files.Count > 0) made.Add(files[0]); break;
                case "%F" or "%U": made.AddRange(files); break;
                case "%i": if (app.Icon.Length > 0) made.AddRange(["--icon", app.Icon]); break;
                case "%c": made.Add(app.Name); break;
                case "%k": made.Add(app.File); break;
                case "%d" or "%D" or "%n" or "%N" or "%v" or "%m": break;
                default: made.Add(part.Replace("%%", "%")); break;
            }
        return made;
    }

    internal static bool Launch(DesktopFile app, params string[] files)
    {
        var command = Command(app, files);
        if (command.Count == 0) return false;
        if (app.Terminal && new[] { "xdg-terminal-exec", "x-terminal-emulator", "gnome-terminal", "konsole", "xterm" }.FirstOrDefault(Tools.Has) is { } terminal)
            command.InsertRange(0, terminal switch { "xdg-terminal-exec" => [terminal], "gnome-terminal" => [terminal, "--"], _ => new[] { terminal, "-e" } });
        return Tools.Launch(command[0], command.Skip(1), app.Folder.Length > 0 && Directory.Exists(app.Folder) ? app.Folder : null);
    }

    /// <summary>Aplikasi pemilik jendela ini, dari nama kelasnya atau berkas programnya.</summary>
    internal static string IdOf(string[] classes, string path)
    {
        if (classes.Length == 0 && path.Length == 0) return "";
        return Ids.GetOrAdd((string.Join('\n', classes), path), _ =>
        {
            var all = All();
            foreach (string name in classes.Reverse())
            {
                if (all.Values.FirstOrDefault(a => a.Class.Equals(name, StringComparison.OrdinalIgnoreCase)) is { } declared) return declared.Id;
                if (all.Values.FirstOrDefault(a => a.Id.Equals(name + ".desktop", StringComparison.OrdinalIgnoreCase)) is { } named) return named.Id;
            }
            foreach (string name in classes.Reverse())
                if (all.Values.FirstOrDefault(a => a.Id.EndsWith("." + name + ".desktop", StringComparison.OrdinalIgnoreCase)) is { } reversed) return reversed.Id;
            string program = Path.GetFileName(path);
            return program.Length == 0 ? "" : all.Values.FirstOrDefault(a => !a.Hidden && Path.GetFileName(Command(a, []).FirstOrDefault() ?? "") == program)?.Id ?? "";
        });
    }

    internal static DesktopFile? Get(string id) => All().GetValueOrDefault(id);
}

public static class InstalledApps
{
    /// <summary>Awalan untuk aplikasi yang dibuka lewat berkas .desktop-nya.</summary>
    public const string Folder = "app:";
    public static List<InstalledApp> List() => [.. DesktopFiles.All().Values.Where(a => !a.Hidden && a.Exec.Length > 0).Select(a => new InstalledApp(a.Name, Folder + a.Id, ProgramOf(a)))];

    /// <summary>Pengelola berkas bawaan desktop ini.</summary>
    public static InstalledApp? FileManager()
    {
        string first = (Tools.Read("xdg-mime", "query", "default", "inode/directory") ?? "").Trim();
        string[] known = [first, "org.gnome.Nautilus.desktop", "org.kde.dolphin.desktop", "nemo.desktop", "thunar.desktop", "caja.desktop", "pcmanfm.desktop"];
        return known.Select(DesktopFiles.Get).OfType<DesktopFile>().FirstOrDefault() is { } app ? new(app.Name, Folder + app.Id, ProgramOf(app)) : null;
    }

    private static string ProgramOf(DesktopFile app)
    {
        // Pembungkus seperti "flatpak run" bukan programnya sendiri; jendelanya dikenali dari nama kelasnya.
        string program = DesktopFiles.Command(app, []).FirstOrDefault() ?? "";
        if (Path.GetFileName(program) is "env" or "flatpak" or "snap" or "sh" or "bash" or "python3" or "gjs") return "";
        string? full = Path.IsPathRooted(program) ? program : Tools.Find(program);
        try { return full is null ? "" : File.ResolveLinkTarget(full, true)?.FullName ?? full; }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return full ?? ""; }
    }
}

/// <summary>Membuka apa pun dengan aplikasi yang tepat.</summary>
public static class Opener
{
    // Program Windows yang disebut kode bersama, dan padanannya di tiap desktop.
    private static readonly Dictionary<string, string[]> Programs = new()
    {
        ["calc.exe"] = ["gnome-calculator", "kcalc", "mate-calc", "galculator", "qalculate-gtk", "xcalc"],
        ["taskmgr.exe"] = ["gnome-system-monitor", "plasma-systemmonitor", "resources", "missioncenter", "xfce4-taskmanager", "mate-system-monitor"],
        ["wt.exe"] = ["x-terminal-emulator", "ptyxis", "gnome-terminal", "kgx", "konsole", "xfce4-terminal", "mate-terminal", "alacritty", "kitty", "xterm"],
    };

    /// <returns>Salah bila tidak ada yang bisa membukanya.</returns>
    public static bool Open(string target, string? arguments = null)
    {
        if (target.StartsWith(InstalledApps.Folder, StringComparison.Ordinal)) return DesktopFiles.Get(target[InstalledApps.Folder.Length..]) is { } app && DesktopFiles.Launch(app);
        // Kode bersama meminta Explorer menyorot berkasnya.
        if (target == "explorer.exe") return Reveal(arguments ?? "");
        if (Programs.TryGetValue(target, out string[]? names)) return names.Select(Tools.Find).FirstOrDefault(p => p is not null) is { } same && Tools.Launch(same, []);
        if (target == ShellPlaces.RecycleBin) target = "trash:///";
        if (target.StartsWith("ms-settings:", StringComparison.Ordinal)) return Settings(target["ms-settings:".Length..]);
        if (target.EndsWith(".desktop", StringComparison.Ordinal) && File.Exists(target) && DesktopFiles.Parse(Path.GetFileName(target), target) is { } own) return DesktopFiles.Launch(own);
        if (arguments is { Length: > 0 } && (Tools.Find(target) ?? (File.Exists(target) ? target : null)) is { } program) return Tools.Launch(program, DesktopFiles.Command(new("", "", "", arguments, "", false, false, "", ""), []));
        bool web = Uri.TryCreate(target, UriKind.Absolute, out var uri) && !uri.IsFile;
        if (!web && !File.Exists(target) && !Directory.Exists(target)) return Tools.Find(target) is { } named && Tools.Launch(named, []);
        return Tools.Find("xdg-open") is { } opener && Tools.Launch(opener, [target]);
    }

    private static bool Reveal(string arguments)
    {
        string path = arguments.Replace("/select,", "").Trim('"');
        if (!File.Exists(path) && !Directory.Exists(path)) return Open(Path.GetDirectoryName(path) is { Length: > 0 } parent && Directory.Exists(parent) ? parent : Environment.GetFolderPath(Environment.SpecialFolder.UserProfile));
        if (Tools.Run("dbus-send", "--session", "--print-reply", "--dest=org.freedesktop.FileManager1", "/org/freedesktop/FileManager1", "org.freedesktop.FileManager1.ShowItems", "array:string:" + new Uri(path).AbsoluteUri.Replace(",", "%2C"), "string:")) return true;
        return Tools.Find("xdg-open") is { } opener && Tools.Launch(opener, [File.Exists(path) ? Path.GetDirectoryName(path)! : path]);
    }

    private static bool Settings(string page)
    {
        string desktop = Desktop.Name;
        string gnome = page switch { "network-wifi" or "network-status" or "network" => "wifi", "bluetooth" => "bluetooth", "sound" => "sound", "display" or "nightlight" => "display", "notifications" => "notifications", "powersleep" or "batterysaver" => "power", "personalization-background" => "background", "regionlanguage" or "dateandtime" => "system", _ => "" };
        if (desktop == "gnome" && Tools.Find("gnome-control-center") is { } control) return Tools.Launch(control, gnome.Length > 0 ? [gnome] : []);
        if (desktop == "kde" && Tools.Find("systemsettings") is { } kde) return Tools.Launch(kde, []);
        return new[] { "gnome-control-center", "systemsettings", "cinnamon-settings", "xfce4-settings-manager", "mate-control-center" }.Select(Tools.Find).FirstOrDefault(p => p is not null) is { } any && Tools.Launch(any, []);
    }
}

internal static class Desktop
{
    /// <summary>gnome, kde, xfce, cinnamon, mate, atau kosong.</summary>
    internal static string Name { get; } = Read(Environment.GetEnvironmentVariable("XDG_CURRENT_DESKTOP") ?? "");
    internal static string Read(string value)
    {
        string text = value.ToLowerInvariant();
        return text.Contains("gnome") || text.Contains("unity") || text.Contains("budgie") ? "gnome" : new[] { "kde", "xfce", "cinnamon", "mate" }.FirstOrDefault(text.Contains) ?? "";
    }
    internal static bool IsWayland => Environment.GetEnvironmentVariable("XDG_SESSION_TYPE") == "wayland" || Environment.GetEnvironmentVariable("WAYLAND_DISPLAY") is { Length: > 0 };
}

public static class StoreApps
{
    public static bool OpenFiles(string id, IEnumerable<string> files) => DesktopFiles.Get(id) is { } app && DesktopFiles.Launch(app, [.. files]);
}

public static class ShortcutFiles
{
    public static ShortcutFile Read(string path)
    {
        string full = Path.GetFullPath(path);
        if (DesktopFiles.Parse(Path.GetFileName(full), full) is not { } app) return new(Path.GetFileNameWithoutExtension(full), full, "", "", "");
        var command = DesktopFiles.Command(app, []);
        return new(app.Name, full, app.Id, command.FirstOrDefault() ?? "", string.Join(' ', command.Skip(1)));
    }

    /// <summary>Aplikasi favorit di panel desktopnya, untuk isi awal Dock.</summary>
    public static ShortcutFile[] Pinned()
    {
        string? list = Tools.Read("gsettings", "get", "org.gnome.shell", "favorite-apps");
        if (list is null || !list.Contains(".desktop")) return [];
        return [.. list.Split('\'').Where(p => p.EndsWith(".desktop", StringComparison.Ordinal)).Select(DesktopFiles.Get).OfType<DesktopFile>().Select(a => Read(a.File) with { Id = a.Id })];
    }
}

/// <summary>Ikon berkas dan aplikasi dari tema ikon desktop.</summary>
public static class ShellIcons
{
    /// <summary>Membaca gambar (PNG, SVG, dan lainnya) pada ukuran ini; diisi aplikasi karena butuh penggambar.</summary>
    public static Func<string, int, IconPixels?> Decode { get; set; } = (_, _) => null;

    private static readonly string[] Pictures = [".png", ".jpg", ".jpeg", ".webp", ".gif", ".bmp", ".svg"];
    private static string? _theme;

    public static IconPixels? Read(string path, int size, bool iconOnly = false)
    {
        if (path.StartsWith(InstalledApps.Folder, StringComparison.Ordinal)) return DesktopFiles.Get(path[InstalledApps.Folder.Length..]) is { } app ? Named(size, app.Icon, "application-x-executable") : null;
        if (path == ShellPlaces.RecycleBin) return Named(size, ShellPlaces.IsRecycleBinEmpty() ? "user-trash" : "user-trash-full", "user-trash");
        if (Directory.Exists(path)) return Named(size, FolderIcon(path), "folder", "inode-directory");
        string kind = Path.GetExtension(path).ToLowerInvariant();
        if (kind == ".desktop" && File.Exists(path) && DesktopFiles.Parse(Path.GetFileName(path), path) is { } link) return Named(size, link.Icon, "application-x-executable");
        if (!iconOnly && Pictures.Contains(kind) && File.Exists(path) && new FileInfo(path).Length < 64 << 20 && Decode(path, size) is { } picture) return picture;
        if (!iconOnly && Thumbnail(path) is { } small && Decode(small, size) is { } made) return made;
        // Program tanpa berkas .desktop memakai ikon aplikasi yang menjalankannya.
        if (File.Exists(path) && DesktopFiles.IdOf([], path) is { Length: > 0 } id && DesktopFiles.Get(id) is { } owner) return Named(size, owner.Icon, "application-x-executable");
        string type = TypeOf(path);
        return Named(size, type.Replace('/', '-'), type.Split('/')[0] + "-x-generic", "text-x-generic");
    }

    private static string FolderIcon(string path)
    {
        string At(Environment.SpecialFolder folder) => Environment.GetFolderPath(folder);
        return path == At(Environment.SpecialFolder.UserProfile) ? "user-home" : path == ShellPlaces.Downloads ? "folder-download" : path == At(Environment.SpecialFolder.MyPictures) ? "folder-pictures"
            : path == At(Environment.SpecialFolder.MyMusic) ? "folder-music" : path == At(Environment.SpecialFolder.MyVideos) ? "folder-videos" : path == At(Environment.SpecialFolder.MyDocuments) ? "folder-documents" : "folder";
    }

    /// <summary>Gambar mini yang sudah dibuat pengelola berkas desktop.</summary>
    private static string? Thumbnail(string path)
    {
        string name = Convert.ToHexStringLower(System.Security.Cryptography.MD5.HashData(Encoding.UTF8.GetBytes(new Uri(Path.GetFullPath(path)).AbsoluteUri))) + ".png";
        string cache = Path.Combine(Environment.GetEnvironmentVariable("XDG_CACHE_HOME") is { Length: > 0 } own ? own : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".cache"), "thumbnails");
        return new[] { "large", "x-large", "normal" }.Select(s => Path.Combine(cache, s, name)).FirstOrDefault(File.Exists);
    }

    private static IconPixels? Named(int size, params string[] names)
    {
        foreach (string name in names) if (name.Length > 0 && FileOf(name, size) is { } file && Decode(file, size) is { } made) return made;
        return null;
    }

    /// <summary>Mencari berkas ikon: tema yang dipakai, lalu tema induknya, lalu hicolor dan pixmaps.</summary>
    internal static string? FileOf(string name, int size)
    {
        if (Path.IsPathRooted(name)) return File.Exists(name) ? name : null;
        if (Path.GetExtension(name) is ".png" or ".svg" or ".xpm") name = Path.GetFileNameWithoutExtension(name);
        _theme ??= (Tools.Read("gsettings", "get", "org.gnome.desktop.interface", "icon-theme") ?? "").Trim().Trim('\'') is { Length: > 0 } chosen ? chosen : "Adwaita";
        var bases = DesktopFiles.DataFolders().Select(d => Path.Combine(d, "icons")).Prepend(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".icons")).Where(Directory.Exists).Distinct().ToArray();
        foreach (string theme in Themes(bases, _theme))
        {
            (int Fit, string File)? best = null;
            foreach (string root in bases.Select(b => Path.Combine(b, theme)).Where(Directory.Exists))
                foreach (string folder in Directory.EnumerateDirectories(root))
                    foreach (string inner in Directory.EnumerateDirectories(folder).Append(folder))
                    {
                        string both = Path.GetFileName(folder) + "/" + Path.GetFileName(inner);
                        if (both.Contains("symbolic")) continue;
                        foreach (string kind in new[] { ".svg", ".png" })
                        {
                            string file = Path.Combine(inner, name + kind);
                            if (!File.Exists(file)) continue;
                            // Terkecil yang masih cukup besar; SVG selalu cukup.
                            int side = kind == ".svg" ? size + 1 : SideOf(both), fit = side >= size ? side - size : 10_000 + size - side;
                            if (best is not { } b || fit < b.Fit) best = (fit, file);
                        }
                    }
            if (best is { } found) return found.File;
        }
        return DesktopFiles.DataFolders().SelectMany(d => new[] { Path.Combine(d, "pixmaps", name + ".png"), Path.Combine(d, "pixmaps", name + ".svg") }).FirstOrDefault(File.Exists);
    }

    private static int SideOf(string folder) => folder.Split('/', 'x', '@').Select(p => int.TryParse(p, out int n) ? n : 0).FirstOrDefault(n => n >= 8);

    private static IEnumerable<string> Themes(string[] bases, string first)
    {
        var seen = new HashSet<string>();
        var next = new Queue<string>([first]);
        while (next.TryDequeue(out string? theme) && seen.Count < 8)
        {
            if (theme == "hicolor" || !seen.Add(theme)) continue;
            yield return theme;
            if (bases.Select(b => Path.Combine(b, theme, "index.theme")).FirstOrDefault(File.Exists) is not { } index) continue;
            foreach (string parent in File.ReadLines(index).FirstOrDefault(l => l.StartsWith("Inherits=", StringComparison.Ordinal))?[9..].Split(',') ?? []) next.Enqueue(parent.Trim());
        }
        if (seen.Add("Adwaita")) yield return "Adwaita";
        yield return "hicolor";
    }

    private static string TypeOf(string path) => (Tools.Read("xdg-mime", "query", "filetype", path) ?? "").Trim().Split(';')[0] is { Length: > 0 } type && type.Contains('/') ? type : "text/plain";

    public static string TypeName(string path)
    {
        if (Directory.Exists(path)) return "Folder";
        string kind = Path.GetExtension(path).TrimStart('.');
        return kind.Length > 0 ? kind.ToUpperInvariant() : TypeOf(path);
    }
}

public static class ShellPlaces
{
    public const string RecycleBin = "shell:RecycleBinFolder";

    public static string Downloads
    {
        get
        {
            string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            try
            {
                // Nama foldernya mengikuti bahasa desktop, misalnya "Unduhan".
                string config = Path.Combine(Environment.GetEnvironmentVariable("XDG_CONFIG_HOME") is { Length: > 0 } own ? own : Path.Combine(home, ".config"), "user-dirs.dirs");
                if (File.Exists(config) && File.ReadLines(config).FirstOrDefault(l => l.StartsWith("XDG_DOWNLOAD_DIR=", StringComparison.Ordinal)) is { } line)
                    return line["XDG_DOWNLOAD_DIR=".Length..].Trim('"').Replace("$HOME", home);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
            return Path.Combine(home, "Downloads");
        }
    }

    private static string Trash => Path.Combine(DesktopFiles.DataFolders().First(), "Trash", "files");
    public static bool IsRecycleBinEmpty()
    {
        try { return !Directory.Exists(Trash) || !Directory.EnumerateFileSystemEntries(Trash).Any(); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return true; }
    }
    public static void EmptyRecycleBin(nint owner) => Tools.Run("gio", "trash", "--empty");
    public static void Recycle(IEnumerable<string> paths) { foreach (string path in paths) Tools.Run("gio", "trash", "--", path); }
    public static void ToggleDesktop() => X11.Ask(X11.Root, "_NET_SHOWING_DESKTOP", X11.Longs(X11.Root, "_NET_SHOWING_DESKTOP").FirstOrDefault() == 1 ? 0 : 1);
}

public static class FileSearch
{
    /// <summary>Berkas yang namanya memuat kata itu; lewat indeks bila ada, kalau tidak dari folder pengguna.</summary>
    public static IReadOnlyList<string> Find(string query, int limit)
    {
        if (query.Trim().Length < 2) return [];
        string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        if (Tools.Read("plocate", "-i", "-b", "-l", (limit * 6).ToString(CultureInfo.InvariantCulture), "--", query) is { Length: > 0 } listed)
            return [.. listed.Split('\n').Where(p => p.StartsWith(home + "/", StringComparison.Ordinal) && !p.Contains("/.")).Take(limit)];
        var (found, until) = (new List<string>(), Environment.TickCount64 + 1200);
        var next = new Queue<string>([home]);
        while (next.TryDequeue(out string? folder) && found.Count < limit && Environment.TickCount64 < until)
        {
            try
            {
                foreach (string item in Directory.EnumerateFileSystemEntries(folder))
                {
                    string name = Path.GetFileName(item);
                    if (name.StartsWith('.') || name is "node_modules" or "bin" or "obj") continue;
                    if (name.Contains(query, StringComparison.CurrentCultureIgnoreCase)) found.Add(item);
                    if (Directory.Exists(item) && File.ResolveLinkTarget(item, false) is null) next.Enqueue(item);
                    if (found.Count >= limit) break;
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        }
        return found;
    }
}

/// <summary>Pengelola berkas di Linux tidak memberi tahu aplikasi lain berkas mana yang sedang dipilih.</summary>
public static class ExplorerSelection
{
    public static bool IsExplorer(nint window) => false;
    public static bool IsListFocused() => false;
    public static Task<string?> GetAsync() => Task.FromResult<string?>(null);
}
