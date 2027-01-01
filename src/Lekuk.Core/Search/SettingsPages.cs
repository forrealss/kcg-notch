namespace Lekuk.Core.Search;

/// <param name="Address">Bagian setelah "ms-settings:".</param>
/// <param name="Also">Kata lain yang mungkin diketik, dalam bahasa Inggris dan Indonesia.</param>
/// <param name="Everywhere">Halamannya juga ada di pengaturan desktop Linux.</param>
public sealed record SettingsPage(string Name, string Address, string Icon, string[] Also, bool Everywhere = false);

/// <summary>Halaman Pengaturan sistem yang paling sering dicari.</summary>
public static class SettingsPages
{
    public static readonly SettingsPage[] All =
    [
        new("Bluetooth", "bluetooth", "\uE702", ["perangkat", "devices"], true),
        new("Wi-Fi", "network-wifi", "\uE701", ["wifi", "internet"], true),
        new("Jaringan dan internet", "network-status", "\uE774", ["network", "ethernet", "proxy"], true),
        new("VPN", "network-vpn", "\uE72E", []),
        new("Hotspot", "network-mobilehotspot", "\uE701", ["tethering"]),
        new("Layar", "display", "\uE7F4", ["display", "resolution", "resolusi", "brightness", "kecerahan", "scale", "monitor"], true),
        new("Cahaya malam", "nightlight", "\uE708", ["night light"], true),
        new("Suara", "sound", "\uE995", ["sound", "volume", "speaker", "audio"], true),
        new("Notifikasi", "notifications", "\uE91C", ["notifications", "do not disturb", "jangan ganggu"], true),
        new("Daya dan baterai", "powersleep", "\uE83F", ["power", "sleep", "battery", "baterai", "tidur"], true),
        new("Penyimpanan", "storagesense", "\uE8B7", ["storage", "disk"]),
        new("Aplikasi terpasang", "appsfeatures", "\uE71D", ["uninstall", "copot", "hapus aplikasi", "apps", "installed apps", "add or remove programs"]),
        new("Aplikasi bawaan", "defaultapps", "\uE71D", ["default apps", "default browser"]),
        new("Aplikasi saat masuk", "startupapps", "\uE7E8", ["startup apps", "autostart"]),
        new("Wallpaper", "personalization-background", "\uE91B", ["background", "latar belakang", "personalization"], true),
        new("Warna", "personalization-colors", "\uE790", ["colors", "dark mode", "mode gelap", "theme", "tema"]),
        new("Layar kunci", "lockscreen", "\uE72E", ["lock screen"]),
        new("Taskbar", "taskbar", "\uE700", []),
        new("Mouse", "mousetouchpad", "\uE7C9", ["mouse", "touchpad", "cursor", "kursor"]),
        new("Keyboard", "typing", "\uE765", ["keyboard", "typing", "papan ketik"]),
        new("Printer", "printers", "\uE8A5", ["printer", "scanner", "pemindai"]),
        new("Bahasa dan wilayah", "regionlanguage", "\uE774", ["language", "region", "bahasa"], true),
        new("Tanggal dan waktu", "dateandtime", "\uE916", ["date", "time", "jam", "timezone", "zona waktu"], true),
        new("Akun", "yourinfo", "\uE77B", ["account", "profile", "profil"]),
        new("Pembaruan Windows", "windowsupdate", "\uE72C", ["windows update", "update"]),
        new("Izin kamera", "privacy-webcam", "\uE722", ["camera", "webcam", "privacy", "privasi"]),
        new("Izin mikrofon", "privacy-microphone", "\uE72E", ["microphone", "mic"]),
        new("Tentang komputer ini", "about", "\uE946", ["about", "specs", "spesifikasi", "pc name"]),
    ];

    /// <returns>0 bila tidak cocok. Nama lain dihitung sedikit lebih rendah daripada namanya sendiri.</returns>
    public static int Score(SettingsPage page, string query) =>
        Math.Max(SearchRank.Score(T(page.Name), query), page.Also.Select(a => SearchRank.Score(a, query) - 30).DefaultIfEmpty().Max());
}
