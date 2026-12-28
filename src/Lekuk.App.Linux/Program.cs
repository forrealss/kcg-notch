using System.Globalization;
using Avalonia;
using Lekuk.Core;

namespace Lekuk.App.Linux;

public static class Program
{
    [STAThread]
    public static int Main(string[] args)
    {
        if (OperatingSystem.IsLinux() && Environment.GetEnvironmentVariable("DISPLAY") is null or "")
        {
            Console.Error.WriteLine("HanzDeck: DISPLAY is not set. An X11 session, or Wayland with XWayland, is required.");
            return 1;
        }
        // Tanggal yang ditulis tanpa budaya harus selalu tanggal Masehi.
        CultureInfo.CurrentCulture = CultureInfo.DefaultThreadCurrentCulture = L.Gregorian(CultureInfo.CurrentCulture);

        string folder = DataFolder.Open();
        using var alone = DataFolder.TryLock(folder);
        if (alone is null) return 0; // sudah berjalan
        ErrorLog.Watch(folder);
        return BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
    }

    public static AppBuilder BuildAvaloniaApp() => AppBuilder.Configure<App>()
        .UsePlatformDetect()
        .With(new X11PlatformOptions { WmClass = "hanzdeck", EnableSessionManagement = false });
}
