using System.Globalization;
using System.Windows;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml.Styling;
using Avalonia.Styling;
using Avalonia.Themes.Fluent;
using Lekuk.App.Ui;
using Lekuk.Core;
using Lekuk.Platform;

namespace Lekuk.App;

/// <summary>Menyusun semua bagian KCG Notch. Urutannya sama dengan App.xaml.cs di Windows.</summary>
public sealed class App : Application
{
    private TrayIcon? _tray;
    private AppServices? _services;
    private SettingsWindow? _settingsWindow;
    private NotchWindow? _notch;
    private IntroWindow? _intro;
    private TourWindow? _tour;
    private LanguageInfo? _language;
    private bool _stopping;
    private Widgets.WidgetHost? _widgets;
    private StandbyService? _standby;
    private Docking.DockHost? _dock;
    private Docking.BarHost? _bar;
    private Spotlight.SpotlightHost? _spotlight;
    private Docking.StageHost? _stage;
    private TopPanel? _panel;

    static App()
    {
        // Teks kosong di WPF adalah "", bukan null. TextBlock diurus penerjemah XAML.
        System.Windows.Controls.TextBox.TextProperty.OverrideDefaultValue<System.Windows.Controls.TextBox>("");
        LineFit.Watch();
        // Potongan (Clip) yang bentuknya diubah di tempat baru sampai ke layar bila elemennya diminta digambar ulang.
        Visual.ClipProperty.Changed.AddClassHandler<Visual>((on, e) =>
        {
            if (e.NewValue is Geometry shape) shape.Changed += (_, _) => { if (on.Clip == shape) on.InvalidateVisual(); };
        });
    }

    public override void Initialize()
    {
        Name = "KCG Notch";
        Words.Start();
        Styles.Add(new FluentTheme());
        // Huruf besar dengan jarak baris rapat boleh melewati barisnya, seperti di WPF.
        Styles.Add(new Avalonia.Styling.Style(x => x.OfType<TextBlock>()) { Setters = { new Avalonia.Styling.Setter(Visual.ClipToBoundsProperty, false) } });
        // Kontrol WPF tidak memotong isinya, misalnya bayangan dan lencana yang menonjol keluar.
        Styles.Add(new Avalonia.Styling.Style(x => x.Is<TemplatedControl>()) { Setters = { new Avalonia.Styling.Setter(Visual.ClipToBoundsProperty, false) } });
        var kit = new ResourceInclude(new Uri("avares://kcgnotch/")) { Source = new Uri("avares://kcgnotch/Ui/Kit.axaml") };
        Resources.MergedDictionaries.Add(kit);
        Resources.MergedDictionaries.Add(new ResourceInclude(new Uri("avares://kcgnotch/")) { Source = new Uri("avares://kcgnotch/Khusus/Bawaan.axaml") });
        // Bagian bawaan Avalonia yang masih terlihat, misalnya dialog berkas, mengikuti terang gelapnya notch.
        RequestedThemeVariant = ThemeVariant.Dark;
        ShellIcons.Decode = Images.Icon;
        ForegroundWatch.Post = work => Dispatcher.UIThread.Post(work);
        OverlayWindow.Own = (hwnd, x, y) =>
        {
            if (!Dispatcher.UIThread.CheckAccess() || Windows.FirstOrDefault(w => w.Id == hwnd) is not { } window) return false;
            window.Position = new PixelPoint(x, y);
            return true;
        };
    }

    public override void OnFrameworkInitializationCompleted()
    {
        base.OnFrameworkInitializationCompleted();
        if (ApplicationLifetime is not IClassicDesktopStyleApplicationLifetime desktop) return; // pengujian menyusunnya sendiri
        desktop.Exit += (_, _) => Close();
        // Dimulai setelah putaran pesannya berjalan, supaya jendela pertama tampil dengan ukuran yang benar.
        Dispatcher.UIThread.Post(() => Start(Program.Arguments));
    }

    private void Start(string[] args)
    {
        FollowScale();
        Core.Docking.DockItem.Files = InstalledApps.FileManager() is { } files ? new(Core.Docking.DockKind.App, files.Name, files.Target) : null;
        if (args is [Program.Snapshot, var folder]) { _ = Diagnostics.RunAsync(folder, Program.Snapshot); return; }
        Instance.Asked += what => Dispatcher.UIThread.Post(what == "quit" ? Quit : Reveal);
        string data = Program.CustomFolder ?? AppServices.DefaultFolder;
        new ErrorLog(data).Watch(this, () => { if (!_stopping) Restart(null); });
        Core.Daily.Backups.Apply(data); // cadangan yang dipilih pengguna sebelum memulai ulang
        _services = CreateServices(data);
        if (_services.Settings.IsNew && args is not [Program.StartedByWindows]) ShowIntro(true, () => Begin(args, true));
        else Begin(args, false);
    }

    // Skala tiap monitor hanya diketahui Avalonia, sedangkan letak jendela dihitung di bagian yang memakai X11 langsung, juga dari thread lain.
    private static void FollowScale()
    {
        var screens = new Avalonia.Controls.Window().Screens; // jendelanya tidak pernah ditampilkan
        Dictionary<(int, int), double> known = [];
        void Read() => known = screens.All.DistinctBy(s => s.Bounds.Position).ToDictionary(s => (s.Bounds.X, s.Bounds.Y), s => s.Scaling);
        Read();
        // Perubahannya datang beruntun, jadi ditunggu sampai tenang.
        var calm = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(300) };
        calm.Tick += (_, _) => { calm.Stop(); DisplayInfo.Forget(); Read(); Microsoft.Win32.SystemEvents.DisplayChanged(); };
        void Restart() { calm.Stop(); calm.Start(); }
        screens.Changed += (_, _) => Restart();
        Messages.LayoutChanged += () => Dispatcher.UIThread.Post(Restart);
        DisplayInfo.Scale = m => known.TryGetValue((m.Left, m.Top), out double scale) && scale > 0 ? scale : known.Values.FirstOrDefault(1);
    }

    private void Begin(string[] args, bool introduced)
    {
        _language = L.Current;
        Guard.QuitRequested = Quit;
        _services!.SettingsRequested += OpenSettings;
        var window = _notch = new NotchWindow(_services);
        window.Show();
        _ = new FloatingLyrics(_services);
        _widgets = new(_services);
        _standby = new(_services) { IsBusy = () => _services.Prompter.IsRunning || Windows.OfType<CaptureOverlay>().Any() };
        _services.ShowStandby = _standby.Show;
        _services.Restart = Restart;
        _services.ShowTour = ShowTour;
        // Bahasa yang diganti di tengah jalan baru rata di semua jendela setelah dimulai ulang.
        _services.ShowIntro = () => ShowIntro(false, () => { if (L.Current != _language) Restart(null); });
        _dock = new(_services);
        _bar = new(_services, _dock);
        _spotlight = new(_services, _dock);
        _stage = new(_services, _dock);
        ReplacePanel();
        _services.StartClock();
        _services.Start();
        _tray = new TrayIcon(window, _services, Quit);

        var s = _services.Settings.Current;
        if (introduced) ShowTour();
        else if (args is [Program.Restarted, _, var section]) OpenSettings(section);
        else if (s.KeepOpen) window.Reveal();
        else if (s.Greeting) window.Greet(T("Halo"));
        if (Program.CustomFolder is null) _services.Updates.Start();
    }

    // Panel GNOME hanya digantikan selama bar atas menyala; notch saja tidak memuat jam dan menu sistemnya.
    private void ReplacePanel()
    {
        var settings = _services!.Settings;
        var panel = _panel = new();
        panel.Changed += () => Dispatcher.UIThread.Post(Microsoft.Win32.SystemEvents.DisplayChanged);
        settings.Changed += Ask;
        Ask();
        _ = panel.StartAsync();

        void Ask() => panel.Want(settings.Current is { BarOn: true, BarReplacePanel: true });
    }

    private void Quit()
    {
        _stopping = true;
        Shutdown();
    }

    // KCG Notch dibuka lagi padahal sudah berjalan.
    private void Reveal()
    {
        if (_intro is not null) _intro.Activate(); else _notch?.Reveal(false);
    }

    private async void ShowTour()
    {
        await Task.Delay(700); // jendela sebelumnya menutup dulu, dan notch sudah di tempatnya
        if (_notch is not { IsVisible: true } || _tour is not null) return;
        _tour = new TourWindow(_notch, _services!.Settings.Current);
        _tour.Closed += (_, _) => _tour = null;
        _tour.Begin();
    }

    private void ShowIntro(bool first, Action then)
    {
        if (_intro is not null) { _intro.Activate(); return; }
        _intro = new IntroWindow(_services!, first);
        _intro.Closed += (_, _) =>
        {
            _intro = null;
            if (!_stopping) then();
        };
        _intro.Show();
        _intro.Activate();
    }

    private void Restart(string? section)
    {
        var start = new System.Diagnostics.ProcessStartInfo(Path.Combine(AppContext.BaseDirectory, "kcgnotch")) { ArgumentList = { Program.Restarted, Environment.ProcessId.ToString(CultureInfo.InvariantCulture) } };
        if (section is not null) start.ArgumentList.Add(section);
        System.Diagnostics.Process.Start(start)?.Dispose();
        Quit();
    }

    public static AppServices CreateServices(string folder)
    {
        Core.Control.Hotkey.SearchKeys = "Ctrl+Alt+F";
        var services = new AppServices(folder);
        if (services.Settings.IsNew) services.Settings.Update(s => HomeCountry.Apply(s, WindowsUser.Country()));
        // Tidak ada di Linux, jadi dibuang juga dari pengaturan versi lama atau yang diimpor dari Windows.
        const Core.Control.ControlModule cast = Core.Control.ControlModule.Cast;
        const Core.Docking.BarItem tray = Core.Docking.BarItem.Tray;
        if (services.Settings.Current is var now && (now.ControlModules.Contains(cast) || now.BarLeft.Contains(tray) || now.BarRight.Contains(tray)))
            services.Settings.Update(s => (s.ControlModules, s.BarLeft, s.BarRight) = ([.. s.ControlModules.Where(m => m != cast)], [.. s.BarLeft.Where(i => i != tray)], [.. s.BarRight.Where(i => i != tray)]));
        L.Use(services.Settings.Current.Language, CultureInfo.CurrentUICulture, CultureInfo.CurrentCulture);
        ApplyClock();
        services.Settings.Changed += ApplyClock; // bahasa baru berlaku setelah KCG Notch dimulai ulang, format jam langsung

        void ApplyClock() => L.UseClock(services.Settings.Current.Clock, CultureInfo.CurrentCulture);

        return services;
    }

    private void OpenSettings(string? section)
    {
        if (_settingsWindow is null)
        {
            _settingsWindow = new SettingsWindow(_services!);
            _settingsWindow.Closed += (_, _) => _settingsWindow = null;
            _settingsWindow.Show();
        }
        if (_settingsWindow.WindowState == WindowState.Minimized) _settingsWindow.WindowState = WindowState.Normal;
        if (section is not null) _settingsWindow.Select(section);
        _settingsWindow.Activate();
    }

    private void Close()
    {
        _stopping = true;
        _tray?.Dispose();
        _panel?.Dispose(); // panelnya kembali sendiri begitu program ini selesai
        _stage?.Dispose();
        _spotlight?.Dispose();
        _bar?.Dispose();
        _dock?.Dispose();
        _standby?.Dispose();
        _widgets?.Dispose();
        _services?.Dispose();
    }
}
