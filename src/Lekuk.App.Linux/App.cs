using System.Globalization;
using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Styling;
using Avalonia.Themes.Fluent;
using Lekuk.Core;
using Lekuk.Linux;

namespace Lekuk.App.Linux;

public sealed class App : Application
{
    private readonly FluentTheme _theme = new();

    public override void Initialize() => Styles.Add(_theme);

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            var settings = new SettingsStore(Path.Combine(DataFolder.Location, "settings.json")).Load();
            L.Use(settings.Language, CultureInfo.CurrentUICulture, CultureInfo.CurrentCulture);
            L.UseClock(settings.Clock, CultureInfo.CurrentCulture);

            var player = new MprisPlayer();
            var window = new NotchWindow(settings, player, new SystemReader());
            desktop.MainWindow = window;
            desktop.Exit += (_, _) => player.Dispose();
            _ = player.StartAsync();
        }
        base.OnFrameworkInitializationCompleted();
    }

    /// <summary>Kontrol bawaan mengikuti warna aksen dan terang gelapnya latar notch.</summary>
    internal static void Follow(Palette palette)
    {
        if (Current is not App app) return;
        var variant = palette.IsLight ? ThemeVariant.Light : ThemeVariant.Dark;
        app._theme.Palettes[variant] = new() { Accent = palette.AccentColor };
        app.RequestedThemeVariant = variant;
    }
}
