using System.Windows;

namespace Lekuk.App.Ui;

/// <summary>Menjaga jendela yang harus terus ada selama Lekuk berjalan: notch, Dock, bar, dan widget.</summary>
public static class Guard
{
    /// <summary>Desktop meminta aplikasinya ditutup.</summary>
    public static Action? QuitRequested { get; set; }

    /// <param name="instead">Yang dilakukan saat Alt+F4 ditekan di sini.</param>
    public static void Keep(Window window, Action? instead = null) => window.Closing += (_, e) =>
    {
        if (e.IsProgrammatic || e.CloseReason is WindowCloseReason.ApplicationShutdown or WindowCloseReason.OSShutdown) return;
        e.Cancel = true;
        instead?.Invoke();
    };
}
