using System.Text;

namespace Lekuk.Core.Search;

public enum AppKind { Work, Creative, Developer, Internet, Social, Entertainment, Games, Utilities, Other }

/// <summary>Menebak jenis aplikasi dari namanya. Windows tidak menyimpan keterangan ini, jadi yang tidak dikenali masuk "Lainnya".</summary>
public static class AppKinds
{
    // Yang lebih khusus didahulukan: "Visual Studio Code" bukan "code" milik aplikasi kantor, "YouTube Music" bukan peramban.
    private static readonly (AppKind Kind, string[] Words)[] Known =
    [
        (AppKind.Games, ["steam", "epic games", "xbox", "game bar", "game", "games", "minecraft", "roblox", "valorant", "riot", "league of legends", "gog galaxy", "ubisoft", "ea app", "battle net", "solitaire", "genshin impact", "hoyoplay", "bluestacks", "ldplayer", "chess", "sudoku", "retroarch", "lutris", "heroic"]),
        (AppKind.Developer, ["visual studio", "code", "vscode", "vscodium", "cursor", "windsurf", "antigravity", "codex", "claude", "github", "git", "gitkraken", "sourcetree", "docker", "podman", "postman", "insomnia", "bruno", "intellij", "pycharm", "webstorm", "phpstorm", "rider", "goland", "clion", "android studio", "jetbrains", "sublime text", "notepad++", "vim", "neovim", "zed", "node js", "nodejs", "python", "idle", "java", "powershell", "command prompt", "terminal", "konsole", "windows powershell", "wsl", "ubuntu", "debian", "developer", "dbeaver", "heidisql", "mysql", "mariadb", "postgresql", "pgadmin", "mongodb", "redis", "tableplus", "xampp", "laragon", "laravel herd", "herd", "wireshark", "putty", "winscp", "filezilla", "termius", "unity", "unity hub", "unreal engine", "godot", "sdk", "arduino", "ollama", "lm studio", "fiddler"]),
        (AppKind.Creative, ["photoshop", "illustrator", "premiere", "after effects", "lightroom", "indesign", "adobe", "creative cloud", "figma", "canva", "blender", "inkscape", "gimp", "krita", "coreldraw", "affinity", "davinci resolve", "capcut", "filmora", "obs", "obs studio", "audacity", "fl studio", "ableton", "reaper", "paint", "paint 3d", "photos", "foto", "clipchamp", "sketchup", "autocad", "3d viewer", "lunacy", "darktable", "kdenlive", "shotcut", "handbrake", "snipping tool", "sharex", "krita"]),
        (AppKind.Entertainment, ["spotify", "music", "musik", "itunes", "netflix", "youtube", "disney", "prime video", "vlc", "media player", "movies", "film", "mpv", "mpc hc", "potplayer", "kmplayer", "winamp", "foobar2000", "tidal", "deezer", "vidio", "viu", "iqiyi", "twitch", "plex", "kodi", "stremio", "kindle", "podcast", "podcasts", "rhythmbox", "sound recorder", "voice recorder"]),
        (AppKind.Social, ["whatsapp", "telegram", "discord", "slack", "teams", "zoom", "skype", "line", "messenger", "signal", "wechat", "viber", "facebook", "instagram", "tiktok", "twitter", "threads", "linkedin", "reddit", "phone link", "google chat", "google meet", "webex", "element", "thunderbird"]),
        (AppKind.Internet, ["chrome", "edge", "firefox", "brave", "opera", "vivaldi", "arc", "zen browser", "tor browser", "chromium", "browser", "safari", "dia", "duckduckgo", "vpn", "warp", "cloudflare", "qbittorrent", "utorrent", "torrent", "internet download manager", "free download manager", "google drive", "onedrive", "dropbox", "mega", "nextcloud", "anydesk", "teamviewer", "rustdesk", "remote desktop", "perplexity", "chatgpt", "gemini", "copilot"]),
        (AppKind.Work, ["word", "excel", "powerpoint", "outlook", "onenote", "access", "publisher", "office", "microsoft 365", "libreoffice", "wps", "onlyoffice", "acrobat", "pdf", "foxit", "sumatrapdf", "notion", "obsidian", "evernote", "todoist", "to do", "trello", "asana", "clickup", "jira", "linear", "calendar", "kalender", "mail", "email", "sticky notes", "notes", "catatan", "zotero", "mendeley", "project", "visio", "power bi", "tableau", "spss", "docs", "sheets", "slides"]),
        (AppKind.Utilities, ["calculator", "kalkulator", "settings", "pengaturan", "setelan", "control panel", "file explorer", "explorer", "files", "task manager", "notepad", "wordpad", "clock", "alarms", "jam", "camera", "kamera", "maps", "weather", "cuaca", "store", "7 zip", "winrar", "nanazip", "bandizip", "everything", "powertoys", "ccleaner", "cleaner", "cpu z", "gpu z", "hwinfo", "hwmonitor", "msi afterburner", "geforce", "nvidia", "amd", "realtek", "intel", "driver", "backup", "recovery", "disk", "defragment", "registry editor", "services", "event viewer", "device manager", "system information", "system configuration", "character map", "magnifier", "narrator", "on screen keyboard", "get help", "feedback hub", "tips", "quick assist", "security", "defender", "antivirus", "malwarebytes", "rufus", "balenaetcher", "crystaldiskinfo", "crystaldiskmark", "speedtest", "logitech", "monitor", "printer", "scan", "run", "tools", "kcg notch", "vantage", "armoury crate", "nitrosense", "predatorsense", "virtualbox", "vmware", "hyper v"]),
    ];

    /// <param name="path">Berkas programnya bila diketahui; game dari Steam dan sejenisnya dikenali dari foldernya.</param>
    public static AppKind Of(string name, string path = "")
    {
        string place = path.Replace('/', '\\');
        if (new[] { @"\steamapps\", @"\Epic Games\", @"\Riot Games\", @"\GOG Games\", @"\XboxGames\" }.Any(f => place.Contains(f, StringComparison.OrdinalIgnoreCase)) && !place.EndsWith("Launcher.exe", StringComparison.OrdinalIgnoreCase)) return AppKind.Games;
        string plain = Plain(name);
        foreach (var (kind, words) in Known)
            if (words.Any(w => plain.Contains($" {w} ", StringComparison.Ordinal))) return kind;
        return AppKind.Other;
    }

    // "Notepad++" tetap utuh, tanda baca lain menjadi spasi.
    private static string Plain(string name)
    {
        var text = new StringBuilder(" ");
        foreach (char c in name.ToLowerInvariant())
            if (char.IsLetterOrDigit(c) || c == '+') text.Append(c);
            else if (text[^1] != ' ') text.Append(' ');
        if (text[^1] != ' ') text.Append(' ');
        return text.ToString();
    }
}
