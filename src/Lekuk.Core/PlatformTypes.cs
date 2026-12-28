using Lekuk.Core.Control;

// Bentuk data yang dipertukarkan dengan sistem operasi, sama untuk Lekuk.Windows dan Lekuk.Linux.
namespace Lekuk.Platform;

/// <param name="Shortcut">Pintasan yang tertulis di menunya, misalnya Ctrl+S.</param>
/// <param name="Command">0 bila hanya membuka submenu.</param>
public sealed record MenuEntry(string Text, string Shortcut, int Command, nint Submenu, bool IsEnabled, bool IsChecked, bool IsSeparator);

/// <param name="Id">AppUserModelID jendela atau programnya; kosong bila tidak ada.</param>
/// <param name="Path">Berkas program; kosong bila Windows menolak menunjukkannya.</param>
public sealed record AppWindow(nint Handle, string Id, string Path, string Title, bool IsMinimized, string Monitor);

public sealed record AudioDevice(string Id, string Name, bool IsHeadset);

/// <param name="Volume">0 sampai 1; null bila tidak ada perangkat suara.</param>
/// <param name="FromKey">Akibat tombol volume, jadi perlu ditampilkan walau nilainya sudah mentok.</param>
public sealed record AudioState(float? Volume = null, bool Muted = false, AudioDevice? Device = null, bool FromKey = false);

/// <param name="IsAudio">Perangkat suara, yang bisa disambungkan dari sini; yang lain menyambung sendiri saat dinyalakan.</param>
public sealed record BluetoothItem(string Id, string Name, bool IsPaired, bool IsConnected, bool CanPair, bool IsAudio)
{
    /// <summary>Alamat perangkatnya, bagian terakhir identitasnya.</summary>
    public string Address => Id[(Id.LastIndexOf('-') + 1)..].Replace(":", "");
}

public enum CameraState { Off, Starting, Running, NoCamera, Denied, Busy }

/// <param name="Pixels">BGRA, baris demi baris dari atas.</param>
public sealed record CameraFrame(int Width, int Height, byte[] Pixels);

/// <param name="Bars">Kekuatan sinyal Wi-Fi 0 sampai 5, null bila bukan Wi-Fi.</param>
public sealed record NetworkState(bool Online, string Name, bool IsWifi, int? Bars);

/// <summary>Null berarti perangkatnya tidak ada.</summary>
public sealed record RadioStates(bool? Wifi, bool? Bluetooth);

/// <param name="Id">Alamat perangkat monitor menurut Windows.</param>
/// <param name="Path">Kosong berarti monitor ini memakai warna polos.</param>
public sealed record MonitorWallpaper(string Id, string Path, int Width, int Height, bool IsPrimary, int Left = 0, int Top = 0);

/// <summary>Batas monitor dalam piksel fisik.</summary>
public readonly record struct MonitorBounds(int Left, int Top, int Width, int Height, string Device);

/// <summary>Bagian monitor di luar taskbar, dalam piksel fisik.</summary>
public readonly record struct WorkArea(string Device, int Left, int Top, int Width, int Height, double Scale, bool IsPrimary);

/// <param name="Short">Dua huruf untuk bar atas, misalnya ID atau EN.</param>
public sealed record InputLanguage(nint Layout, string Name, string Short);

/// <param name="Target">Bisa langsung dijalankan lewat shell, juga untuk aplikasi Microsoft Store.</param>
/// <param name="Path">Berkas program tujuan pintasannya; kosong untuk aplikasi Microsoft Store.</param>
public sealed record InstalledApp(string Name, string Target, string Path = "");

/// <param name="AppId">Bisa dipakai untuk membuka aplikasinya lewat shell:AppsFolder.</param>
public sealed record WindowsNotification(uint Id, string App, string AppId, string Title, string Body, DateTimeOffset At);

public enum ProjectMode { ThisOnly = 1, Duplicate = 2, Extend = 4, SecondOnly = 8 }

/// <summary>Persegi dalam piksel fisik di layar.</summary>
public readonly record struct ScreenRect(int Left, int Top, int Width, int Height)
{
    public bool Contains(int x, int y) => x >= Left && y >= Top && x < Left + Width && y < Top + Height;
}

/// <param name="Pixels">BGRX, 4 byte per piksel, baris dari atas.</param>
public sealed record ScreenImage(ScreenRect Bounds, byte[] Pixels);

public enum SensorSetup { Done, Failed, NoFans, Refused }

/// <summary>Piksel BGRA premultiplied, baris atas lebih dulu.</summary>
public sealed record IconPixels(int Width, int Height, byte[] Data);

/// <param name="Id">AppUserModelID yang tertulis di pintasannya; kosong bila tidak ada.</param>
/// <param name="Target">Berkas program tujuannya.</param>
public sealed record ShortcutFile(string Name, string Path, string Id, string Target, string Arguments);

/// <param name="Signal">0 sampai 100.</param>
/// <param name="Profile">Nama profil yang tersimpan di Windows; kosong bila belum pernah dipakai.</param>
public sealed record WifiNetwork(string Name, int Signal, WifiLock Lock, bool IsConnected, string Profile)
{
    public bool IsKnown => Profile.Length > 0;
    /// <summary>Hanya dipakai penyedianya di Windows.</summary>
    public byte[] Ssid { get; init; } = [];
    public bool Old { get; init; }
}

public enum WifiAccess { Ready, NoPermission, NoDevice }
