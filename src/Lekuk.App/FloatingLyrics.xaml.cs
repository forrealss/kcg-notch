using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Lekuk.App.Pages;
using Lekuk.App.Ui;
using Lekuk.Core;
using Lekuk.Core.Control;
using Lekuk.Core.Desk;
using Lekuk.Core.Media;
using Lekuk.Platform;

namespace Lekuk.App;

/// <summary>Lirik di atas desktop yang bisa digeser atau memenuhi layar: hanya hurufnya, atau di atas warna maupun kaca sampul lagu. Bangun hanya saat baris berganti.</summary>
public partial class FloatingLyrics : Window
{
    private const double HeaderTall = 60, Edge = 28;
    /// <summary>Jarak tombol dari tepi bawah di layar penuh, di atas taskbar dan Dock, dan jarak mouse yang memunculkan tombol buka kunci.</summary>
    private const double FullFoot = 112, UnlockNear = 130;
    /// <summary>Di layar penuh tombolnya menghilang setelah mouse diam selama ini.</summary>
    private static readonly TimeSpan Still = TimeSpan.FromSeconds(2.5), Hint = TimeSpan.FromSeconds(4);
    /// <summary>Tetap tampil sebentar setelah dijeda, supaya tombol putarnya masih bisa ditekan.</summary>
    private static readonly TimeSpan Linger = TimeSpan.FromSeconds(20);
    private static readonly Brush Catch = Frozen(Color.FromArgb(1, 0, 0, 0)), Pill = Frozen(Color.FromArgb(0xB8, 0x10, 0x11, 0x16)), White = Frozen(Colors.White),
        DarkRim = Frozen(Color.FromArgb(0x2E, 0xFF, 0xFF, 0xFF));

    private readonly AppServices _app;
    private readonly DispatcherTimer _next = new();
    /// <summary>Jendela yang tembus klik tidak menerima kabar mouse, jadi letaknya ditanyakan. Hanya berjalan saat terkunci atau layar penuh.</summary>
    private readonly DispatcherTimer _watch = new() { Interval = TimeSpan.FromMilliseconds(80) };
    private readonly Button _play, _lock, _full;
    private MonitorBounds? _screen;
    private (int X, int Y) _cursor;
    private DateTime _movedAt = DateTime.MinValue, _hintUntil = DateTime.MinValue;
    private bool _locked, _offered;
    private ImageSource? _glassOf;
    private ImageBrush? _glass;
    private bool _wanted, _headed = true;
    private DateTime _pausedAt = DateTime.MinValue;
    private bool _isFull;
    private string _dressed = "";

    public FloatingLyrics(AppServices app)
    {
        _app = app;
        InitializeComponent();
        Controls.Children.Add(Make.IconButton("\uE892", T("Lagu sebelumnya"), () => _ = _app.Media.Previous(), true));
        Controls.Children.Add(_play = Make.IconButton("\uE768", T("Putar"), () => _ = _app.Media.PlayPause(), true));
        Controls.Children.Add(Make.IconButton("\uE893", T("Lagu berikutnya"), () => _ = _app.Media.Next(), true));
        Controls.Children.Add(new Border { Width = 8 });
        Controls.Children.Add(Make.IconButton("\uE790", T("Ganti latar lirik"), () => _app.Settings.Update(s => s.LyricsBack = (LyricsBack)(((int)s.LyricsBack + 1) % Enum.GetValues<LyricsBack>().Length)), true));
        Controls.Children.Add(_full = Make.IconButton("\uE740", T("Lirik layar penuh"), ToggleFull, true));
        Controls.Children.Add(_lock = Make.IconButton("\uE72E", T("Kunci. Arahkan mouse ke liriknya untuk membuka lagi."), () => _app.Settings.Update(s => s.FloatingLyricsLocked = true), true));
        Controls.Children.Add(Make.IconButton("\uE8BB", T("Tutup lirik melayang"), () => _app.Settings.Update(s => s.FloatingLyrics = false), true));
        foreach (var button in Controls.Children.OfType<Button>()) (button.Focusable, button.Width) = (false, 30);
        _play.FontSize = 14;

        Unlock.Click += (_, e) => { e.Handled = true; _app.Settings.Update(s => s.FloatingLyricsLocked = false); };
        _locked = app.Settings.Current.FloatingLyricsLocked;

        _next.Tick += (_, _) => Update();
        _watch.Tick += (_, _) => Watch();
        _app.Media.Changed += Update;
        _app.Settings.Changed += Update;
        _app.ThemeChanged += Update;
        _app.FullscreenChanged += Update;
        this.MouseEnter += (_, _) => ShowHeader();
        this.MouseLeave += (_, _) => { ShowHeader(); Update(); };
        this.MouseLeftButtonDown += (_, e) =>
        {
            if (e.ClickCount == 2) { ToggleFull(); return; }
            if (_screen is not null) return;
            DragMove();
            _app.Settings.Update(s => (s.FloatingLyricsX, s.FloatingLyricsY) = (Left, Top));
        };
        SourceInitialized += (_, _) => { OverlayWindow.MakeOverlay(Handle); Guard.Keep(this); };
        Closed += (_, _) => Leave();
    }

    /// <summary>Digambar di luar layar, untuk pemeriksa tampilan.</summary>
    internal bool IsOffscreen { get; init; }
    internal bool Pointed { get; set; }
    /// <summary>Letak mouse buatan, untuk pemeriksa tampilan.</summary>
    internal Func<(int X, int Y)>? Mouse { get; set; }

    private nint Handle => new WindowInteropHelper(this).Handle;

    private void ToggleFull() => _app.Settings.Update(s => s.LyricsFull = !s.LyricsFull);

    private void Leave()
    {
        _next.Stop();
        _watch.Stop();
        _app.Media.Changed -= Update;
        _app.Settings.Changed -= Update;
        _app.ThemeChanged -= Update;
        _app.FullscreenChanged -= Update;
    }

    public void Update()
    {
        _next.Stop();
        var s = _app.Settings.Current;
        var media = _app.Media.Current;
        if (media is { IsPlaying: true } or null) _pausedAt = DateTime.MinValue;
        else if (_pausedAt == DateTime.MinValue) _pausedAt = DateTime.Now;
        bool lingers = media is { IsPlaying: false } && IsVisible && (this.IsMouseOver || DateTime.Now - _pausedAt < Linger);
        if (!s.FloatingLyrics || _app.IsFullscreen || _app.Media.Lyrics is not { IsSynced: true } lyrics || media is null || !media.IsPlaying && !lingers)
        {
            Reveal(false);
            return;
        }

        // Ukuran biasa dulu: layar penuh memakai layar tempat jendela itu berada.
        if (!IsVisible) _screen = null;
        else FindScreen(s);
        Dress(s);
        Track.Text = media.Title;
        Artist.Text = media.Artist;
        Cover.ImageSource = _app.Media.Cover;
        MusicPage.ShowPlayState(_play, media.IsPlaying);
        if (!IsVisible)
        {
            Place(s.FloatingLyricsX, s.FloatingLyricsY);
            Show();
            if (s.LyricsFull) { FindScreen(s); Dress(s); }
            UpdateLayout();
        }
        Reveal(true);
        // Setelah dikunci, tombolnya diperlihatkan sebentar supaya jelas di mana membukanya.
        if (s.FloatingLyricsLocked && !_locked) _hintUntil = DateTime.Now + Hint;
        _locked = s.FloatingLyricsLocked;
        if (!_locked && _screen is null) _watch.Stop();
        else if (!_watch.IsEnabled) _watch.Start();
        Watch();

        var position = _app.Media.LyricPosition;
        Words.Show(lyrics, lyrics.IndexAt(position), position, media.IsPlaying ? media.Rate : 0, s.LyricsGlow);
        var wait = !media.IsPlaying ? TimeSpan.FromSeconds(2) : lyrics.UntilNext(position) is { } soon ? soon / Math.Max(0.1, media.Rate) : (TimeSpan?)null;
        if (wait is not { } until) return;
        _next.Interval = TimeSpan.FromMilliseconds(Math.Clamp(until.TotalMilliseconds + 5, 15, 10_000));
        _next.Start();
    }

    private void FindScreen(AppSettings s)
    {
        if (!s.LyricsFull) { _screen = null; return; }
        if (IsOffscreen) { _screen = new(0, 0, 1280, 720, ""); return; }
        var (x, y) = OverlayWindow.Position(Handle);
        var (right, bottom) = Native.ToScreen(Box, new Point(Box.ActualWidth, Box.ActualHeight)) is var end ? ((int)end.X, (int)end.Y) : default;
        int middleX = (x + Math.Max(x, right)) / 2, middleY = (y + Math.Max(y, bottom)) / 2;
        _screen = DisplayInfo.All().FirstOrDefault(m => middleX >= m.Left && middleY >= m.Top && middleX < m.Left + m.Width && middleY < m.Top + m.Height) is { Width: > 0 } found ? found : DisplayInfo.Primary();
    }

    /// <summary>Menampilkan tombol buka kunci saat mouse di dekatnya. Hanya di atas tombol itu jendelanya berhenti tembus klik.</summary>
    private void Watch()
    {
        if (!IsVisible) { _watch.Stop(); return; }
        var now = DateTime.Now;
        bool offer = false, over = false;
        if (!IsOffscreen)
        {
            var cursor = Mouse?.Invoke() ?? DisplayInfo.Cursor();
            if (cursor != _cursor) (_cursor, _movedAt) = (cursor, now);
            if (_locked && _wanted)
            {
                Rect button = OnScreen(Unlock), near = _screen is null ? OnScreen(Box) : button;
                double reach = _screen is null ? 0 : UnlockNear * button.Width / Math.Max(1, Unlock.ActualWidth);
                near = new Rect(near.X - reach, near.Y - reach, near.Width + reach * 2, near.Height + reach * 2);
                var at = new Point(cursor.X, cursor.Y);
                offer = now < _hintUntil || near.Contains(at);
                over = offer && button.Contains(at);
            }
        }
        offer |= _locked && Pointed;
        OverlayWindow.SetClickThrough(Handle, _locked && !over);
        if (offer != _offered)
        {
            _offered = offer;
            Unlock.IsHitTestVisible = offer;
            Unlock.Play(OpacityProperty, offer ? 1 : 0, offer ? 140 : 240);
        }
        ShowHeader();
    }

    private static Rect OnScreen(FrameworkElement element) =>
        new(Native.ToScreen(element, default), Native.ToScreen(element, new Point(element.ActualWidth, element.ActualHeight)));

    /// <summary>Ukuran, latar, dan warna hurufnya menurut pengaturan.</summary>
    private void Dress(AppSettings s)
    {
        var full = _screen;
        double scale = full is { } on && !IsOffscreen ? DisplayInfo.ScaleOf(on) : 1;
        string look = $"{full}|{scale}|{s.LyricsBack}|{s.LyricsInk}|{s.LyricsHeader}|{s.FloatingLyricsLocked}|{s.LyricsSize}|{s.LyricsLines}|{s.LyricsWidth}|{s.LyricsCentered}|{s.LyricsBlur}|{s.LyricsBackOpacity}|{s.Accent}|{s.Hotkeys.GetHashCode()}|{Ui.Theme.IsLight}|{Ui.Theme.Tone.Top}|{_app.Media.CoverTone}|{_app.Media.Cover?.GetHashCode()}";
        if (look == _dressed) return;
        bool first = _dressed.Length == 0, wasFull = _isFull;
        _isFull = full is not null;
        _dressed = look;

        bool solid = s.LyricsBack == LyricsBack.Solid, light = solid && Ui.Theme.IsLight;
        bool song = s.LyricsBack == LyricsBack.Song;
        double strength = s.LyricsBackOpacity / 100.0;
        var ground = solid ? Ui.Theme.Tone.Top : song ? Deep(_app.Media.CoverTone ?? Rgb.Parse(s.Accent)) : new Rgb(0x12, 0x13, 0x18);
        var ink = s.LyricsInk switch
        {
            LyricsInk.Accent => Clear(Rgb.Parse(s.Accent), ground, light),
            LyricsInk.Cover when _app.Media.CoverTone is { } cover => Clear(cover, ground, light),
            _ => light ? Ui.Theme.Tone.Text : new Rgb(255, 255, 255),
        };
        int before = (s.LyricsLines - 1) / 2;
        // Latar yang tipis tidak cukup gelap untuk hurufnya, jadi bayangannya dipakai lagi.
        bool shaded = s.LyricsBack == LyricsBack.None || song && strength < 0.6;
        double size = s.LyricsSize;
        void Write() => Words.Dress(size, before, s.LyricsLines - 1 - before, s.LyricsCentered, s.LyricsBlur, shaded, Color.FromRgb(ink.R, ink.G, ink.B));
        // Di layar penuh tombolnya selalu bisa dimunculkan, supaya selalu ada jalan keluar.
        bool header = full is not null || s.LyricsHeader != LyricsHeader.Never;
        Header.Show(header);
        if (full is { } screen)
        {
            double wide = screen.Width / scale, high = screen.Height / scale;
            size *= LyricsSizing.Growth(wide, high);
            Write();
            if (LyricsSizing.Shrink(Words.Span, high) is < 1 and var less) { size = Math.Floor(size * less); Write(); }
            (Words.Height, Words.MaxWidth) = (Words.Span, wide * 0.84);
            if (IsOffscreen) (Width, Height) = (wide, high);
            else Blanket(screen);
        }
        else
        {
            Write();
            (Words.Height, Words.MaxWidth) = (double.NaN, double.PositiveInfinity);
            (Width, Height) = (s.LyricsWidth, Math.Ceiling(Words.Span + Edge + (header ? HeaderTall : 0)));
            if (wasFull) { Place(s.FloatingLyricsX, s.FloatingLyricsY); OverlayWindow.SetTopmost(Handle, true); }
            else if (IsVisible && !first) Place(Left, Top);
        }
        Settle(s, full is not null);
        // Baris di tepi memudar, bukan terpotong.
        double tall = Words.Span, soft = Math.Min(full is null ? 26 : 60, size * 0.8);
        Words.OpacityMask = s.LyricsLines == 1 ? null : Native.Line([new(Colors.Transparent, 0), new(Colors.Black, soft / tall), new(Colors.Black, 1 - soft / tall), new(Colors.Transparent, 1)], 90);

        Tint.BorderBrush = s.LyricsBack == LyricsBack.None || full is not null ? null : light ? (Brush)this.FindResource("Track") : DarkRim;
        Plate.Show(s.LyricsBack == LyricsBack.Glass);
        Plate.Opacity = Math.Min(1, 0.25 + strength * 0.75);
        Tint.Background = s.LyricsBack switch
        {
            LyricsBack.Glass => new SolidColorBrush(Color.FromArgb((byte)(90 + 80 * strength), 0x0C, 0x0D, 0x12)),
            LyricsBack.Solid => new SolidColorBrush(Color.FromArgb((byte)(255 * strength), ground.R, ground.G, ground.B)),
            LyricsBack.Song when ground.Mix(new Rgb(0, 0, 0), 0.5) is var low =>
                Native.Line(Color.FromArgb((byte)(255 * strength), ground.R, ground.G, ground.B), Color.FromArgb((byte)(255 * strength), low.R, low.G, low.B), 90),
            _ => null,
        };
        if (s.LyricsBack == LyricsBack.Glass) _ = GlassAsync();
        Background = s.FloatingLyricsLocked ? Brushes.Transparent : Catch;
        Header.Background = s.LyricsBack == LyricsBack.None || full is not null ? Pill : Brushes.Transparent;
        // Di layar penuh tombolnya di atas pil gelap, apa pun latarnya.
        Resources["Fg"] = light && full is null ? new SolidColorBrush(Color.FromRgb(Ui.Theme.Tone.Text.R, Ui.Theme.Tone.Text.G, Ui.Theme.Tone.Text.B)) : White;
        ShowHeader();
    }

    /// <summary>Di layar penuh tombolnya pindah ke tengah bawah, jauh dari notch.</summary>
    private void Settle(AppSettings s, bool full)
    {
        Plate.CornerRadius = Tint.CornerRadius = new CornerRadius(full ? 0 : 26);
        Tint.BorderThickness = new Thickness(full ? 0 : 1);
        Grid.SetRow(Header, full ? 2 : 0);
        Header.MaxWidth = full ? 620 : double.PositiveInfinity;
        Header.Margin = full ? new Thickness(0, 8, 0, FullFoot) : new Thickness(0, 0, 0, 8);
        (_full.Content, _full.ToolTip) = full ? ("\uE923", T("Kembali ke ukuran biasa")) : ("\uE740", T("Lirik layar penuh"));
        System.Windows.Automation.AutomationProperties.SetName(_full, (string)_full.ToolTip);
        (Unlock.HorizontalAlignment, Unlock.VerticalAlignment) = full ? (HorizontalAlignment.Center, VerticalAlignment.Bottom) : (HorizontalAlignment.Right, VerticalAlignment.Top);
        // Sampul yang selalu tampil tetap di tempatnya saat terkunci, jadi tombolnya di atasnya.
        Unlock.Margin = full ? new Thickness(0, 0, 0, FullFoot + 22 + (s.LyricsHeader == LyricsHeader.Always ? 58 : 0)) : new Thickness(0, 22, 24, 0);
        UnlockKeys.Text = s.Hotkeys.FirstOrDefault(k => k.Action == HotkeyAction.LyricsLock)?.Combo?.Display ?? "";
        UnlockKeys.Show(UnlockKeys.Text.Length > 0);
    }

    /// <summary>Memenuhi layar ini, di belakang notch, bar, Dock, dan taskbar supaya semuanya tetap terjangkau.</summary>
    private void Blanket(MonitorBounds m)
    {
        ScreenCapture.Cover(Handle, new(m.Left, m.Top, m.Width, m.Height));
        OverlayWindow.SetLowestTopmost(Handle);
        foreach (var notch in Application.Current.Windows.OfType<NotchWindow>())
            if (new WindowInteropHelper(notch).Handle is var above && above != 0 && OverlayWindow.IsAbove(Handle, above)) OverlayWindow.PlaceBelow(Handle, above);
    }

    /// <summary>Warna lagu yang cukup gelap untuk huruf putih.</summary>
    private static Rgb Deep(Rgb color)
    {
        for (double k = 0; k < 1; k += 0.05) if (color.Mix(new Rgb(0, 0, 0), k) is var fitted && fitted.Contrast(new Rgb(255, 255, 255)) >= 8.5) return fitted;
        return new Rgb(0, 0, 0);
    }

    /// <summary>Warna yang cukup kontras di atas latarnya.</summary>
    private static Rgb Clear(Rgb color, Rgb ground, bool light)
    {
        var goal = light ? new Rgb(0, 0, 0) : new Rgb(255, 255, 255);
        for (double k = 0; k < 1; k += 0.05) if (color.Mix(goal, k) is var fitted && fitted.Contrast(ground) >= 8) return fitted;
        return goal;
    }

    private async Task GlassAsync()
    {
        var cover = _app.Media.Cover;
        if (cover == _glassOf && _glass is not null) { Plate.Background = _glass; return; }
        _glassOf = cover;
        if (cover is not BitmapSource picture) { Plate.Background = _glass = null; return; }
        var soft = await Painter.Run(() =>
        {
            const int width = 120, height = 60;
            var pixels = Images.Fill(picture, width, height);
            Blur.Soften(pixels, width, height, 13);
            return Images.FromPixels(pixels, width, height);
        });
        if (cover != _app.Media.Cover) return;
        _glass = new ImageBrush(soft) { Stretch = Stretch.UniformToFill };
        RenderOptions.SetBitmapScalingMode(Plate, BitmapScalingMode.HighQuality);
        Plate.Background = _glass;
    }

    private void ShowHeader()
    {
        var s = _app.Settings.Current;
        // Di layar penuh mouse selalu berada di atasnya, jadi yang dilihat gerakannya.
        bool pointed = Pointed || this.IsMouseOver && (_screen is null || Header.IsMouseOver || DateTime.Now - _movedAt < Still);
        bool show = s.LyricsHeader == LyricsHeader.Always || (_screen is not null || s.LyricsHeader == LyricsHeader.Hover) && !s.FloatingLyricsLocked && pointed;
        Header.IsHitTestVisible = show;
        Controls.Show(!s.FloatingLyricsLocked);
        if (show == _headed) return;
        _headed = show;
        Header.Play(OpacityProperty, show ? 1 : 0, show ? 160 : 260);
    }

    private void Reveal(bool show)
    {
        if (show == _wanted) return;
        _wanted = show;
        Box.Play(OpacityProperty, show ? 1 : 0, show ? 320 : 240, new CubicEase { EasingMode = EasingMode.EaseOut }, done: () => { if (!_wanted && IsVisible) Hide(); });
    }

    // Posisi tersimpan bisa berada di monitor yang sudah dilepas, atau jendelanya baru saja membesar.
    private void Place(double? x, double? y)
    {
        if (IsOffscreen) { (Left, Top) = (-20000, 0); return; }
        var area = SystemParameters.WorkArea;
        double left = SystemParameters.VirtualScreenLeft, top = SystemParameters.VirtualScreenTop, right = left + SystemParameters.VirtualScreenWidth, bottom = top + SystemParameters.VirtualScreenHeight;
        bool valid = x is { } a && y is { } b && a > left - Width / 2 && a < right - Width / 2 && b > top - Height / 2 && b < bottom - Height / 2;
        Left = valid ? Math.Clamp(x!.Value, left, Math.Max(left, right - Width)) : area.Left + (area.Width - Width) / 2;
        Top = valid ? Math.Clamp(y!.Value, top, Math.Max(top, bottom - Height)) : area.Bottom - Height - 24;
    }

    private static SolidColorBrush Frozen(Color color)
    {
        var brush = new SolidColorBrush(color);
        brush.Freeze();
        return brush;
    }
}
