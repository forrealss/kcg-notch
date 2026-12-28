using Lekuk.Core;
using Lekuk.Platform;

namespace Lekuk.App;

/// <summary>Ikon di panel desktop. GNOME menampilkannya lewat ekstensi AppIndicator, yang sudah terpasang di Ubuntu.</summary>
public sealed class TrayIcon : IDisposable
{
    private readonly Avalonia.Controls.TrayIcon _icon;
    private readonly AppServices _app;
    private bool? _light;

    public TrayIcon(NotchWindow window, AppServices app, Action exit)
    {
        _app = app;
        var settings = app.Settings;
        var menu = new NativeMenu();
        var refresh = new List<Action>();
        void Add(string text, Action run) => menu.Items.Add(Item(text, run));
        void Check(NativeMenu into, string text, Func<bool> on, Action run)
        {
            var item = Item(text, run);
            item.ToggleType = MenuItemToggleType.CheckBox;
            refresh.Add(() => item.IsChecked = on());
            into.Items.Add(item);
        }

        Add(T("Sematkan / lepas notch"), window.TogglePin);
        Add(T("Pengaturan…"), () => app.OpenSettings());
        Add(T("Cari"), () => app.OpenPage(NotchPage.Search));
        Add(T("Tanya AI"), () => app.OpenPage(NotchPage.Chat));
        Add(T("Tangkap layar"), () => _ = app.Capture.AreaAsync());
        Check(menu, T("Mode tenang"), () => settings.Current.QuietMode, () => settings.Update(s => s.QuietMode = !s.QuietMode));
        Check(menu, T("Tampilkan widget"), () => settings.Current.WidgetsOn, () => Widgets.WidgetHost.Enable(app, !settings.Current.WidgetsOn));
        // Lirik yang terkunci tembus klik, jadi kuncinya harus bisa dibuka dari luar jendelanya.
        var (lyrics, follow, _) = LyricsLock(settings);
        refresh.Add(follow);
        menu.Items.Add(lyrics);
        Add(T("Layar siaga"), () => app.ShowStandby());

        var trigger = new NativeMenu();
        Check(trigger, T("Arahkan mouse"), () => settings.Current.Trigger == NotchTrigger.Hover, () => settings.Update(s => s.Trigger = NotchTrigger.Hover));
        Check(trigger, T("Klik"), () => settings.Current.Trigger == NotchTrigger.Click, () => settings.Update(s => s.Trigger = NotchTrigger.Click));
        menu.Items.Add(new NativeMenuItem(T("Buka dengan")) { Menu = trigger });
        var fps = new NativeMenu();
        foreach (int? rate in new int?[] { null, 30, 60, 120, 144 }) Check(fps, rate?.ToString() ?? T("Otomatis"), () => settings.Current.Fps == rate, () => settings.Update(s => s.Fps = rate));
        menu.Items.Add(new NativeMenuItem(T("FPS animasi")) { Menu = fps });
        menu.Items.Add(new NativeMenuItemSeparator());
        Add(T("Tutup HanzDeck"), exit);

        void Refresh() { foreach (var step in refresh) step(); }
        Refresh();
        settings.Changed += Refresh;

        _icon = new Avalonia.Controls.TrayIcon { ToolTipText = "HanzDeck", Menu = menu };
        Paint();
        _icon.IsVisible = true;
        _icon.Clicked += (_, _) => window.TogglePin();
        app.ThemeChanged += Paint;
        // Cadangan saat notch disembunyikan aplikasi layar penuh, dan untuk peringatan yang memang diminta tampil di desktop.
        app.Alerts.Raised += alert => { if (!window.IsVisible || alert.Desktop) _ = Notifications.ShowAsync(alert.Title, alert.Body); };
    }

    internal static (NativeMenuItem Item, Action Refresh, Action Press) LyricsLock(SettingsService settings)
    {
        void Press() => settings.Update(s => s.FloatingLyricsLocked = !s.FloatingLyricsLocked);
        var item = Item("", Press);
        return (item, () => (item.IsVisible, item.Header) = (settings.Current.FloatingLyrics, settings.Current.FloatingLyricsLocked ? T("Buka kunci lirik melayang") : T("Kunci lirik melayang")), Press);
    }

    private static NativeMenuItem Item(string text, Action run)
    {
        var item = new NativeMenuItem(text);
        item.Click += (_, _) => run();
        return item;
    }

    // Panel terang butuh ikon gelap, dan sebaliknya.
    private void Paint()
    {
        bool light = WindowsTheme.TaskbarIsLight();
        if (light == _light) return;
        _light = light;
        var image = new RenderTargetBitmap(new PixelSize(32, 32));
        using (var dc = image.CreateDrawingContext()) foreach (var (column, row) in Ui.Logo.Tiles) dc.DrawRectangle(light ? Brushes.Black : Brushes.White, null, new Rect(2 + column * 10, 2 + row * 10, 8, 8));
        _icon.Icon = new WindowIcon(image);
    }

    public void Dispose()
    {
        _app.ThemeChanged -= Paint;
        _icon.IsVisible = false;
        _icon.Dispose();
    }
}
