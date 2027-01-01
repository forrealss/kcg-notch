using Lekuk.App.Ui;
using System.Globalization;
using System.Net.Sockets;
using System.Text;
using Lekuk.Core;

namespace Lekuk.App;

public static class Program
{
    /// <summary>Dijalankan desktop saat pengguna masuk, bukan dibuka pengguna.</summary>
    public const string StartedByWindows = "--mulai";
    /// <summary>Diikuti nomor proses lama yang ditunggu sampai selesai, dan bagian pengaturan yang dibuka lagi.</summary>
    public const string Restarted = "--lanjut";
    /// <summary>Menggambar semua tampilan ke folder ini, untuk pemeriksaan.</summary>
    public const string Snapshot = "--snapshot";
    /// <summary>Meminta KCG Notch yang sedang berjalan untuk ditutup, dipakai skrip pemasang.</summary>
    public const string QuitMode = "--tutup";

    /// <summary>LEKUK_DATA memindahkan folder data, misalnya untuk pengujian, dan membuat instance terpisah.</summary>
    public static string? CustomFolder { get; } = Environment.GetEnvironmentVariable("LEKUK_DATA") is { Length: > 0 } folder && Path.TrimEndingDirectorySeparator(Path.GetFullPath(folder)) is var full && full != DefaultFolder ? full : null;

    /// <summary>Menurut standar XDG, biasanya ~/.local/share/hanzdeck. Nama lamanya dipertahankan supaya data pengguna tidak hilang.</summary>
    public static string DefaultFolder => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData, Environment.SpecialFolderOption.DoNotVerify), "hanzdeck");

    internal static string[] Arguments { get; private set; } = [];

    [STAThread]
    public static int Main(string[] args)
    {
        if (OperatingSystem.IsLinux() && Environment.GetEnvironmentVariable("DISPLAY") is null or "")
        {
            Console.Error.WriteLine("KCG Notch: DISPLAY is not set. An X11 session, or Wayland with XWayland, is required.");
            return 1;
        }
        // Tanggal yang ditulis tanpa budaya, misalnya kunci di basis data, harus selalu tanggal Masehi.
        CultureInfo.CurrentCulture = CultureInfo.DefaultThreadCurrentCulture = L.Gregorian(CultureInfo.CurrentCulture);
        Arguments = args;
        string folder = CustomFolder ?? DefaultFolder;
        Open(folder);
        if (args is [Restarted, var before, ..] && int.TryParse(before, out int old))
            try { System.Diagnostics.Process.GetProcessById(old).WaitForExit(15_000); } catch (ArgumentException) { } // sudah selesai
        using var alone = Instance.TryStart(folder);
        if (alone is null)
        {
            if (args is not [StartedByWindows]) Instance.Tell(folder, args is [QuitMode] ? "quit" : "show");
            return 0;
        }
        if (args is [QuitMode]) return 0;
        return BuildAvaloniaApp().StartWithClassicDesktopLifetime(args, ShutdownMode.OnExplicitShutdown);
    }

    /// <summary>Folder yang baru dibuat hanya bisa dibaca pemiliknya.</summary>
    private static void Open(string folder)
    {
        if (OperatingSystem.IsWindows()) Directory.CreateDirectory(folder);
        else Directory.CreateDirectory(folder, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
    }

    public static AppBuilder BuildAvaloniaApp() => AppBuilder.Configure<App>().UsePlatformDetect().With(new X11PlatformOptions { WmClass = "kcgnotch", EnableSessionManagement = false, OverlayPopups = false }).With(Fonts.Options());
}

/// <summary>Satu KCG Notch per folder data. Yang dibuka belakangan hanya menitip pesan ke yang sudah berjalan.</summary>
internal sealed class Instance : IDisposable
{
    private readonly FileStream _lock;
    private readonly Socket? _door;
    private readonly string _path;

    /// <summary>Isinya "show" atau "quit"; dipanggil dari thread latar.</summary>
    internal static event Action<string>? Asked;

    private Instance(FileStream held, string path)
    {
        (_lock, _path) = (held, path);
        try
        {
            File.Delete(path);
            _door = new(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified);
            _door.Bind(new UnixDomainSocketEndPoint(path));
            _door.Listen(4);
            _ = Task.Run(ListenAsync);
        }
        catch (Exception ex) when (ex is SocketException or IOException or ArgumentException) { _door = null; }
    }

    private static string DoorOf(string folder) => Path.Combine(folder, "pintu");

    /// <returns>Null bila sudah ada yang berjalan. Kuncinya dilepas sistem sendiri saat prosesnya berakhir, termasuk bila macet.</returns>
    internal static Instance? TryStart(string folder)
    {
        try { return new(new FileStream(Path.Combine(folder, "hanzdeck.lock"), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None), DoorOf(folder)); }
        catch (IOException) { return null; }
    }

    internal static void Tell(string folder, string what)
    {
        try
        {
            using var door = new Socket(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified);
            door.Connect(new UnixDomainSocketEndPoint(DoorOf(folder)));
            door.Send(Encoding.ASCII.GetBytes(what));
        }
        catch (Exception ex) when (ex is SocketException or ArgumentException) { }
    }

    private async Task ListenAsync()
    {
        var text = new byte[16];
        try
        {
            while (true)
            {
                using var guest = await _door!.AcceptAsync();
                int length = await guest.ReceiveAsync(text);
                string what = Encoding.ASCII.GetString(text, 0, length);
                if (what is "show" or "quit") Asked?.Invoke(what);
            }
        }
        catch (Exception ex) when (ex is SocketException or ObjectDisposedException) { }
    }

    public void Dispose()
    {
        _door?.Dispose();
        try { File.Delete(_path); } catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        _lock.Dispose();
    }
}
