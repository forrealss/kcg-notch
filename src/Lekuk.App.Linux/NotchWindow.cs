using System.Diagnostics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Platform;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Threading;
using Lekuk.Core;
using Lekuk.Core.Media;
using Lekuk.Linux;

namespace Lekuk.App.Linux;

/// <summary>Notch di tepi atas layar. Kapan ia terbuka ditentukan <see cref="NotchController"/>, sama seperti di Windows.</summary>
public sealed class NotchWindow : Window
{
    private const double CanvasWidth = NotchRules.PanelWidth + 40, PanelHeight = 214, HeaderHeight = 50, Bounce = 28;

    private readonly AppSettings _settings;
    private readonly SystemReader _reader;
    private readonly Palette _palette;
    private readonly NotchShape _shape;
    private readonly IdleBar _idle;
    private readonly Panel _root;
    private readonly Grid _open;
    private readonly RectangleGeometry _clip = new();
    private readonly LayoutTransformControl _scaler;
    private readonly MusicPage _music;
    private readonly SystemPage _system;
    private readonly Button _musicTab, _systemTab, _pin;
    private readonly Stopwatch _time = Stopwatch.StartNew();
    private readonly DispatcherTimer _delay = new(DispatcherPriority.Input), _tick = new() { Interval = TimeSpan.FromSeconds(1) };
    private readonly double _top;
    private double _scale = 1;
    private bool _inside;
    private int _move;
    private ClickArea? _area;
    private MediaInfo? _media;
    private byte[]? _coverBytes;
    private Bitmap? _cover;
    private (PowerState Power, int? Cpu, MemoryState? Memory, int? Temperature) _stats;

    public NotchController Controller { get; } = new();
    internal NotchShape Shape => _shape;
    internal IdleBar Idle => _idle;

    public NotchWindow(AppSettings settings, IMediaPlayer player, SystemReader reader)
    {
        (_settings, _reader) = (settings, reader);
        _palette = new(settings, Application.Current?.PlatformSettings?.GetColorValues().ThemeVariant == PlatformThemeVariant.Light);
        App.Follow(_palette);
        Controller.Trigger = settings.Trigger;
        bool floating = settings.Style == NotchStyle.Floating;
        _top = floating ? settings.TopMargin : 0;

        Title = "HanzDeck";
        WindowDecorations = WindowDecorations.None;
        TransparencyLevelHint = [WindowTransparencyLevel.Transparent];
        Background = Brushes.Transparent;
        CanResize = ShowInTaskbar = ShowActivated = false;
        Topmost = true;
        WindowStartupLocation = WindowStartupLocation.Manual;
        // Pengelola jendela memperlakukannya seperti panel: tidak merebut fokus, tidak ikut Alt+Tab, dan tampil di semua ruang kerja.
        X11Properties.SetNetWmWindowType(this, X11NetWmWindowType.Dock);

        _shape = new() { Floating = floating, Fill = _palette.Surface, ClosedHeight = settings.ClosedHeight, OpenWidth = NotchRules.PanelWidth, OpenHeight = PanelHeight };
        _idle = new(settings, _palette) { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Top, Height = settings.ClosedHeight };
        _music = new(player, _palette) { Margin = new Thickness(32, 0, 32, 16) };
        _system = new(_palette) { Margin = new Thickness(32, 0, 32, 16) };
        _musicTab = Make.IconButton(Icons.Music, T("Musik"), _palette.Dim);
        _systemTab = Make.IconButton(Icons.System, T("Sistem"), _palette.Dim);
        _pin = Make.IconButton(Icons.Pin, T("Sematkan tetap terbuka"), _palette.Dim);
        _musicTab.Click += (_, _) => Show(_music);
        _systemTab.Click += (_, _) => Show(_system);
        _pin.Click += (_, _) => { Controller.TogglePin(); UpdatePin(); };

        var tabs = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4, Children = { _musicTab, _systemTab } };
        var header = new DockPanel { Margin = new Thickness(24, 8, 24, 0), LastChildFill = false, Children = { tabs, _pin } };
        DockPanel.SetDock(tabs, Dock.Left);
        DockPanel.SetDock(_pin, Dock.Right);
        var pages = new Panel { Children = { _music, _system } };
        Grid.SetRow(pages, 1);
        _open = new()
        {
            RowDefinitions = new($"{HeaderHeight},*"), Width = NotchRules.PanelWidth, Height = PanelHeight, Opacity = 0, IsHitTestVisible = false, Clip = _clip,
            HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Top, Children = { header, pages },
        };
        var body = new Panel { Margin = new Thickness(0, _top, 0, 0), Children = { _shape, _idle, _open } };
        _root = new() { Width = CanvasWidth, Height = _top + PanelHeight + Bounce, Background = Brushes.Transparent, Children = { body } };
        Content = _scaler = new() { Child = _root, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top };

        var quit = new MenuItem { Header = T("Tutup HanzDeck") };
        quit.Click += (_, _) => Close();
        _root.ContextMenu = new() { Items = { quit } };

        _root.PointerMoved += (_, e) => Point(e.GetPosition(_root));
        _root.PointerExited += (_, _) => Point(null);
        _root.PointerReleased += (_, e) =>
        {
            if (e.InitialPressMouseButton != MouseButton.Left || !Covers(e.GetPosition(_root))) return;
            Controller.Clicked(_time.Elapsed);
            Arm();
            UpdatePin();
        };
        Controller.OpenChanged += OnOpenChanged;
        _delay.Tick += (_, _) => { _delay.Stop(); Controller.Tick(_time.Elapsed); Arm(); };
        _tick.Tick += (_, _) => Sample();
        player.Changed += (media, cover) => Dispatcher.UIThread.Post(() => Play(media, cover));

        Show(_music);
        UpdatePin();
        Place();
        Sample();
    }

    protected override void OnOpened(EventArgs e)
    {
        base.OnOpened(e);
        if (TryGetPlatformHandle() is { HandleDescriptor: "XID" } handle) _area = ClickArea.For(handle.Handle);
        Screens.Changed += OnScreensChanged;
        ScalingChanged += OnScreensChanged;
        Place();
        _tick.Start();
        if (_settings.KeepOpen) { Controller.TogglePin(); UpdatePin(); }
    }

    // Compositor bisa dinyalakan atau dimatikan selagi notch berjalan.
    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == ActualTransparencyLevelProperty && _area is not null) Shaped();
    }

    protected override void OnClosed(EventArgs e)
    {
        Screens.Changed -= OnScreensChanged;
        _tick.Stop();
        _delay.Stop();
        _area?.Dispose();
        base.OnClosed(e);
    }

    private void OnScreensChanged(object? sender, EventArgs e) => Place();

    /// <summary>Menaruh jendela di tengah atas layar, dengan skala menurut lebar layarnya.</summary>
    private void Place()
    {
        if ((Screens.All.FirstOrDefault(s => s.DisplayName == _settings.NotchMonitor) ?? Screens.Primary ?? Screens.All.FirstOrDefault()) is not { } screen) return;
        double width = screen.Bounds.Width / screen.Scaling;
        _scale = NotchRules.Scale(_settings.ScalePercent, width) / 100.0;
        _scaler.LayoutTransform = new ScaleTransform(_scale, _scale);
        (Width, Height) = (CanvasWidth * _scale, _root.Height * _scale);
        double left = (width - Width) / 2 + NotchRules.Offset(_settings.NotchOffset, width, _scale);
        Position = new(screen.Bounds.X + (int)Math.Round(left * screen.Scaling), screen.Bounds.Y);
        Shaped();
    }

    private void Sample()
    {
        _stats = (_reader.Power(), _reader.SampleCpu() ?? _stats.Cpu, _reader.Memory(), _reader.Temperature());
        UpdateIdle();
        if (!Controller.IsOpen) return;
        _system.Update(_stats.Cpu, _stats.Memory, _stats.Temperature, _stats.Power);
        _music.Refresh();
    }

    /// <summary>Lagu baru dari pemutar; dipanggil di thread tampilan.</summary>
    internal void Play(MediaInfo? media, byte[]? cover)
    {
        _media = media;
        if (cover != _coverBytes)
        {
            var old = _cover;
            (_coverBytes, _cover) = (cover, Decode(cover));
            Dispatcher.UIThread.Post(() => old?.Dispose(), DispatcherPriority.Background); // sesudah gambar penggantinya terpasang
        }
        _music.Update(media, _cover);
        UpdateIdle();
    }

    private static Bitmap? Decode(byte[]? bytes)
    {
        if (bytes is null) return null;
        try
        {
            using var stream = new MemoryStream(bytes);
            return Bitmap.DecodeToWidth(stream, 320);
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or NotSupportedException or IOException) { return null; } // bukan gambar yang dikenal
    }

    private void UpdateIdle()
    {
        _idle.Update(DateTime.Now, new(_stats.Power.Percent, _stats.Cpu, _stats.Memory?.Percent) { Temperature = _stats.Temperature }, _stats.Power, _media, _cover);
        _idle.Width = double.NaN; // lebar yang lama jangan ikut terukur
        _idle.Measure(Size.Infinity);
        _shape.ClosedWidth = _idle.Width = _idle.DesiredSize.Width;
        Shaped();
    }

    internal void Show(Control page)
    {
        (_music.IsVisible, _systemTab.Foreground, _musicTab.Foreground) = (page == _music, page == _system ? _palette.AccentText : _palette.Dim, page == _music ? _palette.AccentText : _palette.Dim);
        _system.IsVisible = page == _system;
        _system.Update(_stats.Cpu, _stats.Memory, _stats.Temperature, _stats.Power);
    }

    internal void ShowSystem() => Show(_system);

    private void UpdatePin() => _pin.Foreground = Controller.IsPinned ? _palette.AccentText : _palette.Dim;

    /// <summary>Hanya bentuk notch yang menangkap mouse, bukan seluruh jendelanya.</summary>
    private void Point(Point? at)
    {
        bool inside = at is { } p && Covers(p);
        if (inside == _inside) return;
        _inside = inside;
        if (inside) Controller.PointerEntered(_time.Elapsed); else Controller.PointerLeft(_time.Elapsed);
        Arm();
    }

    private bool Covers(Point p)
    {
        var size = _shape.Current;
        // Tepi atas layar ikut dihitung, supaya kursor yang mentok di sana tetap mengenai notch melayang.
        return p.Y >= 0 && p.Y <= _top + size.Height && Math.Abs(p.X - CanvasWidth / 2) <= size.Width / 2;
    }

    private void Arm()
    {
        _delay.Stop();
        if (Controller.Due is not { } due) return;
        _delay.Interval = due > _time.Elapsed ? due - _time.Elapsed : TimeSpan.Zero;
        _delay.Start();
    }

    private void OnOpenChanged(bool open)
    {
        if (open) Sample();
        _open.IsHitTestVisible = open;
        double from = _shape.Progress, to = open ? 1 : 0, length = (open ? 420 : 280) * (_settings.FastAnimation ? 0.55 : 1);
        int move = ++_move; // gerakan yang lama berhenti begitu arahnya berbalik
        TimeSpan? start = null;
        RequestAnimationFrame(Step);

        void Step(TimeSpan now)
        {
            if (move != _move) return;
            double t = Math.Min(1, (now - (start ??= now)).TotalMilliseconds / length);
            _shape.Progress = t >= 1 ? to : from + (to - from) * (open ? Springy(t) : 1 - Math.Pow(1 - t, 3));
            Shaped();
            if (t < 1) RequestAnimationFrame(Step);
        }
    }

    // Sama dengan BackEase 0,28 di versi Windows: lewat sedikit, lalu kembali.
    private static double Springy(double t) => 1 - (Math.Pow(1 - t, 3) - (1 - t) * 0.28 * Math.Sin(Math.PI * (1 - t)));

    /// <summary>Menyesuaikan isi dan area klik dengan bentuknya sekarang.</summary>
    private void Shaped()
    {
        double p = Math.Clamp(_shape.Progress, 0, 1);
        var size = _shape.Current;
        _idle.Opacity = Math.Clamp(1 - p * 3, 0, 1);
        _open.Opacity = Math.Clamp((p - 0.35) / 0.5, 0, 1);
        _clip.Rect = new Rect((NotchRules.PanelWidth - size.Width) / 2, 0, size.Width, size.Height);
        double pixels = _scale * RenderScaling, wide = size.Width + 2 * _shape.Shoulder;
        _area?.Set((int)((CanvasWidth - wide) / 2 * pixels), 0, (int)Math.Ceiling(wide * pixels), (int)Math.Ceiling((_top + size.Height) * pixels), ActualTransparencyLevel != WindowTransparencyLevel.Transparent);
    }
}
