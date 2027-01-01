using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using Lekuk.App.Docking;
using Lekuk.App.Ui;
using Lekuk.Core;
using Lekuk.Core.Daily;
using Lekuk.Core.Docking;
using Lekuk.Core.Search;
using Lekuk.Platform;

namespace Lekuk.App.Spotlight;

/// <summary>Kolom cari di tengah layar. Awalnya hanya kolomnya; hasil dan semua aplikasi baru turun saat diminta.</summary>
public sealed class SpotlightWindow : SummonedWindow
{
    private enum Mode { Bar, Results, Apps }

    private const double Wide = 740, Bar = 62, Corner = 28, Side = 12, AppsHeight = 436;
    private const int Across = 7;

    private readonly DockHost _host;
    private readonly DockPlate _plate = new();
    private readonly SpotlightShade _shade = new();
    private readonly Grid _root = new(), _clip = new() { ClipToBounds = true, Width = Wide, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(SpotlightShade.Room) };
    private readonly Grid _body = new() { VerticalAlignment = VerticalAlignment.Top };
    private readonly ScaleTransform _zoom = new(1, 1);
    private readonly TextBlock _ghost = Make.Text("", "Dim", 22);
    private readonly Button _side;
    private readonly SpotlightResults _results;
    private readonly DockPanel _apps = new() { Margin = new Thickness(0, 10, 0, 0) };
    private readonly StackPanel _kinds = new() { Orientation = Orientation.Horizontal };
    private readonly ListBox _grid = new();
    private MonitorBounds _monitor;
    private Mode _show;
    private double _most = 440, _dpi = 1;
    private (KnownApp App, AppKind Kind)[] _known = [];
    private AppKind? _kind;
    private KnownApp? _first;

    public SpotlightWindow(AppServices app, DockHost host) : base(app, "Spotlight", T("Cari aplikasi, berkas, atau pengaturan"), 22)
    {
        _host = host;
        _results = new(app, this) { Chosen = Run, Pinned = Pin };
        _results.Changed += () => { if (_show == Mode.Results) Fit(false); ShowGhost(); };

        // Kolomnya sudah jelas terpakai, jadi garis tanda fokus dan latarnya tidak diperlukan.
        Box.Resources["Accent"] = Brushes.Transparent;
        Box.SetResourceReference(TextBoxBase.CaretBrushProperty, "Fg");
        (Box.Background, Box.Padding, Box.VerticalAlignment) = (Brushes.Transparent, new Thickness(0, 8, 0, 8), VerticalAlignment.Center);
        (_ghost.IsHitTestVisible, _ghost.HorizontalAlignment) = (false, HorizontalAlignment.Left);

        var glass = Make.Glyph("\uE721", 20);
        glass.Margin = new Thickness(22, 2, 14, 0);
        glass.Tint("FgDim");
        // Satu tombol di ujung kanan: membuka semua aplikasi, lalu menjadi X untuk kembali ke kolomnya saja.
        _side = Make.IconButton("", "", () => { if (_show == Mode.Bar) ShowApps(); else Back(); });
        (_side.Width, _side.Height, _side.Margin, _side.VerticalAlignment) = (40, 40, new Thickness(8, 0, 12, 0), VerticalAlignment.Center);
        var bar = new DockPanel { Height = Bar };
        DockPanel.SetDock(_side, System.Windows.Controls.Dock.Right);
        bar.Children.Add(glass);
        bar.Children.Add(_side);
        bar.Children.Add(new Grid { Children = { _ghost, Box } });

        var line = new Border { Height = 1, Margin = new Thickness(18, 0, 18, 0), VerticalAlignment = VerticalAlignment.Top };
        line.SetResourceReference(Border.BackgroundProperty, "Track");
        BuildApps();
        _body.Children.Add(_results);
        _body.Children.Add(_apps);
        _body.Children.Add(line);
        var stack = new DockPanel().Reads();
        DockPanel.SetDock(bar, System.Windows.Controls.Dock.Top);
        stack.Children.Add(bar);
        stack.Children.Add(_body);
        _clip.Children.Add(stack);

        _shade.Moved += height =>
        {
            _clip.Height = height;
            _plate.Move(new Rect(SpotlightShade.Room, SpotlightShade.Room, Wide, height), _screen);
        };
        _root.RenderTransform = _zoom;
        _root.RenderTransformOrigin = Native.Origin(0.5, 0.2);
        _root.Children.Add(_shade);
        _root.Children.Add(_plate);
        _root.Children.Add(_clip);
        Content = _root;

        Box.TextChanged += (_, _) => OnText();
        this.PreviewKeyDown += OnKey;
        App.Apps.Changed += () => { if (IsOpen) _ = LoadAsync(); };
        KeyboardNavigation.SetTabNavigation(_body, KeyboardNavigationMode.Continue);
    }

    private Rect _screen;
    private AppSettings Settings => App.Settings.Current;
    protected override UIElement Face => _root;
    protected override void Leaving() => _results.Stop();
    internal SpotlightResults Results => _results;
    /// <summary>Untuk pemeriksa tampilan.</summary>
    internal void Search(string text) => (Box.Text, Box.CaretIndex) = (text, text.Length);
    internal double Extent => _clip.ActualHeight;

    // ---- Membuka ----

    /// <summary>Menyiapkan semuanya di belakang layar sebelum pertama kali dipanggil.</summary>
    public void Warm()
    {
        new WindowInteropHelper(this).EnsureHandle();
        QuickText.Warm();
        // Yang memakai tampilan Inggris sering tetap menulis perintah dalam bahasa wilayahnya.
        string home = System.Globalization.CultureInfo.InstalledUICulture.TwoLetterISOLanguageName, region = System.Globalization.CultureInfo.CurrentCulture.TwoLetterISOLanguageName;
        foreach (string code in new[] { home, region }.Distinct().Where(c => L.Available.Any(l => l.Code == c))) _ = Task.Run(() => QuickText.In(code).Task("a", DateTime.UnixEpoch));
        _ = LoadAsync();
        _ = _results.PrepareAsync();
        foreach (var monitor in DisplayInfo.All()) _ = _host.Glass.GetAsync(monitor, 100);
    }

    public async Task OpenAsync()
    {
        Begin();
        _monitor = Passive ? DisplayInfo.Primary() : DisplayInfo.AtCursor();
        _dpi = Passive ? VisualTreeHelper.GetDpi(this).DpiScaleX : DisplayInfo.ScaleOf(_monitor);
        _results.ActualScale = _dpi;
        Turn(Mode.Bar);
        // Kaca yang belum siap menyusul; kolomnya tidak menunggu.
        var glass = Settings.DockMaterial == DockMaterial.Glass ? _host.Glass.GetAsync(_monitor, 100) : Task.FromResult<ImageSource?>(null);
        bool ready = glass.IsCompletedSuccessfully;
        Place();
        Dress(ready ? glass.Result : null);
        Fit(true);
        _root.Play(OpacityProperty, 1, 120, from: 0);
        var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
        foreach (var side in new[] { ScaleTransform.ScaleXProperty, ScaleTransform.ScaleYProperty }) _zoom.Play(side, 1, 190, ease, 0.965);
        Show();
        if (!ready) _ = DressLater(glass);
        if (Passive) { await LoadAsync(); await _results.PrepareAsync(); return; }
        if (!await SettleAsync()) return;
        QuickText.Warm();
        _ = LoadAsync();
        _ = _results.PrepareAsync();
    }

    private async Task DressLater(Task<ImageSource?> glass) => Dress(await glass);

    private void Dress(ImageSource? glass)
    {
        Ui.Theme.Fill(Resources, Settings, Settings.DockTheme);
        bool light = Ui.Theme.IsLightFor(Settings.DockTheme);
        // Warnanya tetap terasa, tetapi cukup pekat supaya teks kecil terbaca di atas wallpaper apa pun.
        _plate.Dress(glass, light, glass is null ? 97 : light ? 70 : 62, Corner, true);
        _shade.Dress(Wide, Corner, light);
    }

    private void Place()
    {
        var area = DisplayInfo.WorkAreas().FirstOrDefault(a => a.Device == _monitor.Device);
        if (area.Scale == 0) area = new(_monitor.Device, _monitor.Left, _monitor.Top, _monitor.Width, _monitor.Height, _dpi, true);
        const double room = SpotlightShade.Room;
        double wide = area.Width / _dpi, tall = area.Height / _dpi, top = Math.Max(24, tall * 0.19);
        // Di layar pendek kolomnya naik dulu, baru hasilnya memendek.
        top = Math.Max(16, Math.Min(top, tall - Bar - AppsHeight - 24));
        _most = Math.Clamp(tall - top - Bar - 24, 160, AppsHeight);
        (Width, Height) = (Wide + room * 2, Bar + _most + room * 2);
        double x = area.Left / _dpi + (wide - Wide) / 2 - room, y = area.Top / _dpi + top - room;
        _screen = new Rect(_monitor.Left / _dpi - x, _monitor.Top / _dpi - y, _monitor.Width / _dpi, _monitor.Height / _dpi);
        if (!Passive) OverlayWindow.Move(Hwnd, (int)Math.Round(x * _dpi), (int)Math.Round(y * _dpi));
    }

    private void Fit(bool now)
    {
        double body = _show switch { Mode.Apps => _most, Mode.Results => Math.Clamp(_results.Wanted, Math.Min(_most, _results.Least), _most), _ => 0 };
        if (body > 0) _body.Height = body;
        _shade.Grow(Bar + body, now);
    }

    // ---- Isi ----

    private void Turn(Mode show)
    {
        _show = show;
        _results.Show(show == Mode.Results);
        _apps.Show(show == Mode.Apps);
        bool open = show != Mode.Bar;
        string label = open ? T("Kembali") : T("Semua aplikasi");
        (_side.Content, _side.FontSize, _side.ToolTip) = (open ? "\uE711" : "\uE8A9", open ? 15 : 18, label);
        AutomationProperties.SetName(_side, label);
        Box.Tag = show == Mode.Apps ? T("Semua aplikasi") : T("Cari aplikasi, berkas, atau pengaturan");
    }

    /// <summary>Kembali ke kolomnya saja, dari hasil maupun dari semua aplikasi.</summary>
    internal void Back()
    {
        Turn(Mode.Bar);
        if (Box.Text.Length > 0) Box.Text = "";
        Fit(false);
        if (!Passive) Box.Focus();
    }

    private void OnText()
    {
        if (_show == Mode.Apps) { FillApps(); return; }
        bool searching = Box.Text.Trim().Length > 0;
        if (searching != (_show == Mode.Results)) Turn(searching ? Mode.Results : Mode.Bar);
        _results.Search(Box.Text);
        if (!searching) Fit(false);
        ShowGhost();
    }

    /// <summary>Lanjutan nama hasil terbaik, tampil redup di belakang ketikan; panah kanan melengkapinya.</summary>
    private void ShowGhost()
    {
        string typed = Box.Text, rest = "";
        if (_show == Mode.Results && _results.Selected is { } hit)
        {
            if (Completion is { } whole) rest = whole[typed.Length..] + (hit.File.Length > 0 && hit.App is null ? "" : "  —  " + hit.Detail);
            else if (hit.Kind is ResultKind.App or ResultKind.Setting or ResultKind.Page && typed.Trim().Length > 0) rest = "  —  " + (hit.Title.Equals(typed.Trim(), StringComparison.CurrentCultureIgnoreCase) ? hit.Detail : hit.Title);
        }
        double from = rest.Length == 0 ? 0 : Make.WidthOf(typed.Replace(' ', '\u00A0'), Box.FontSize), room = Wide - 130 - from;
        _ghost.Text = room > 60 ? rest : "";
        (_ghost.Margin, _ghost.MaxWidth, _ghost.TextTrimming) = (new Thickness(from + 2, 0, 0, 0), Math.Max(0, room), TextTrimming.CharacterEllipsis);
    }

    private string? Completion => _results.Selected is { } hit && hit.Kind is not (ResultKind.Web or ResultKind.Answer or ResultKind.Command) && Box.Text.Length > 0
        && hit.Title.Length > Box.Text.Length && hit.Title.StartsWith(Box.Text, StringComparison.CurrentCultureIgnoreCase) ? hit.Title : null;

    private void Run(SearchResult result)
    {
        if (result.Waits) return;
        // Yang hanya menyalin atau mencatat mengembalikan pengguna ke pekerjaannya; selain itu sesuatu yang lain dibuka.
        Dismiss(result.Kind is ResultKind.Command || result.Kind == ResultKind.Answer && result.Score > 1500);
        result.Run();
    }

    private Action? Pin(SearchResult result) => result.App is { } app && Settings.DockOn && Settings.DockItems.All(i => i.Target != app.Target)
        ? () => { Dismiss(true); _host.Actions.Pin(new(app.Name, app.Target, app.Path)); } : null;

    // ---- Semua aplikasi ----

    private sealed record Line(Func<FrameworkElement> Create, string Name = "") { public override string ToString() => Name; }

    private void BuildApps()
    {
        var row = new ScrollViewer { Content = _kinds, HorizontalScrollBarVisibility = ScrollBarVisibility.Hidden, VerticalScrollBarVisibility = ScrollBarVisibility.Disabled, Focusable = false, Margin = new Thickness(16, 0, 16, 6) };
        _ = new SideScroll(row);
        DockPanel.SetDock(row, System.Windows.Controls.Dock.Top);
        (_grid.BorderThickness, _grid.Background, _grid.Focusable, _grid.Margin) = (default, Brushes.Transparent, false, new Thickness(Side + 4, 0, 4, 8));
        _grid.SetResourceReference(ForegroundProperty, "Fg");
        KeyboardNavigation.SetTabNavigation(_grid, KeyboardNavigationMode.Continue);
        KeyboardNavigation.SetDirectionalNavigation(_grid, KeyboardNavigationMode.Continue);
        Native.Lines(_grid, line => (line as Line)?.Create());
        _apps.Children.Add(row);
        _apps.Children.Add(_grid);
    }

    internal void ShowApps()
    {
        _kind = null;
        Turn(Mode.Apps);
        Box.Text = "";
        _ghost.Text = "";
        FillApps();
        FillKinds();
        Fit(false);
        if (!Passive) Box.Focus();
    }

    private async Task LoadAsync()
    {
        IReadOnlyList<InstalledApp> apps;
        try { apps = await App.Apps.GetAsync(); }
        catch (Exception ex) when (ex is System.Runtime.InteropServices.COMException or InvalidCastException) { return; }
        var next = apps.Where(a => !StartLayout.IsNoise(a.Name)).DistinctBy(a => (a.Name, a.Target)).Select(a => (new KnownApp(a.Name, a.Target, a.Path), AppKinds.Of(a.Name, a.Path))).ToArray();
        if (_known.AsSpan().SequenceEqual(next)) return;
        _known = next;
        if (_show == Mode.Apps) { FillKinds(); FillApps(); }
    }

    private void FillKinds()
    {
        _kinds.Children.Clear();
        Add(T("Semua"), null);
        foreach (var kind in _known.Select(a => a.Kind).Distinct().Order()) Add(KindName(kind), kind);

        void Add(string label, AppKind? kind)
        {
            var chip = Make.Chip(label, _kind == kind, () => { if (_kind == kind) return; _kind = kind; FillApps(); });
            (chip.Margin, chip.Focusable) = (new Thickness(0, 0, 4, 0), false);
            _kinds.Children.Add(chip);
        }
    }

    private void FillApps()
    {
        string query = Box.Text.Trim();
        var apps = _known.Where(a => _kind is null || a.Kind == _kind).Select(a => a.App);
        KnownApp[] shown = query.Length == 0 ? [.. apps] : [.. apps.Select(a => (App: a, Score: SearchRank.Score(a.Name, query))).Where(a => a.Score > 0).OrderByDescending(a => a.Score).Select(a => a.App)];
        _first = query.Length > 0 ? shown.FirstOrDefault() : null;
        var lines = new List<Line>();
        // Yang disematkan berada di baris paling atas, terpisah garis dari sisanya.
        if (query.Length == 0 && _kind is null && Settings.StartPins is { Length: > 0 } pins)
        {
            foreach (var part in pins.Select(p => _known.FirstOrDefault(a => Same(a.App.Target, p.Target)).App ?? new KnownApp(p.Name, p.Target)).Chunk(Across)) lines.Add(new(() => Cells(part), T("Disematkan")));
            lines.Add(new(() => { var line = new Border { Height = 1, Margin = new Thickness(6, 4, 14, 8) }; line.SetResourceReference(Border.BackgroundProperty, "Track"); return line; }));
        }
        foreach (var part in shown.Chunk(Across)) lines.Add(new(() => Cells(part)));
        if (shown.Length == 0) lines.Add(new(() => { var note = Make.Text(T("Tidak ada aplikasi yang cocok"), "Dim"); note.Margin = new Thickness(10, 14, 0, 0); return note; }));
        _grid.ItemsSource = lines;
        if (lines.Count > 0) _grid.ScrollIntoView(lines[0]);
    }

    private UniformGrid Cells(KnownApp[] apps)
    {
        const double icon = 46;
        var grid = new UniformGrid { Rows = 1, Columns = Across, Width = Across * Math.Floor((Wide - 2 * Side - 16) / Across), HorizontalAlignment = HorizontalAlignment.Left };
        foreach (var app in apps)
        {
            var image = new Image { Width = icon, Height = icon };
            RenderOptions.SetBitmapScalingMode(image, BitmapScalingMode.HighQuality);
            Load(image, app, icon, PinOf(app)?.Icon ?? "");
            var name = new TextBlock { Text = app.Name, FontSize = 12, TextAlignment = TextAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis, Margin = new Thickness(0, 7, 0, 0) };
            var cell = Make.Clickable(new StackPanel { Children = { image, name } }, () => Open(app));
            cell.MouseRightButtonUp += (_, e) => { e.Handled = true; Menu(app); };
            cell.KeyDown += (_, e) =>
            {
                if (e.Key != Key.Apps && !(e.SystemKey == Key.F10 && Keyboard.Modifiers == ModifierKeys.Shift)) return;
                e.Handled = true;
                Menu(app, cell);
            };
            Drag(cell, app);
            (cell.Height, cell.Padding, cell.HorizontalContentAlignment, cell.ToolTip) = (92, new Thickness(5, 0, 5, 0), HorizontalAlignment.Stretch, app.Name.Length > 14 ? app.Name : null);
            AutomationProperties.SetName(cell, app.Name);
            grid.Children.Add(cell);
        }
        return grid;
    }

    private static bool Same(string a, string b) => a.Equals(b, StringComparison.OrdinalIgnoreCase);
    private DockItem? PinOf(KnownApp app) => Settings.StartPins.FirstOrDefault(p => Same(p.Target, app.Target));
    private void Open(KnownApp app) { Dismiss(false); Shell.Open(app.Target, PinOf(app)?.Arguments); }

    /// <summary>Sematannya berubah selagi jendelanya terbuka.</summary>
    internal void PinsChanged() { if (_show == Mode.Apps) FillApps(); }

    /// <summary>Bisa diseret ke Dock untuk disematkan.</summary>
    private static void Drag(Button cell, KnownApp app)
    {
        Point? from = null;
        cell.PreviewMouseLeftButtonDown += (_, e) => from = e.GetPosition(cell);
        cell.PreviewMouseLeftButtonUp += (_, _) => from = null;
        cell.PreviewMouseMove += (_, e) =>
        {
            if (from is not { } start || e.LeftButton != MouseButtonState.Pressed || (e.GetPosition(cell) - start).Length < 8) return;
            from = null;
            DragDrop.DoDragDrop(cell, new DataObject(DockWindow.AppFormat, app.Name + "\n" + app.Target), DragDropEffects.Link);
        };
    }

    /// <param name="beside">Dibuka lewat keyboard, jadi menunya di dekat tombol ini.</param>
    internal void Menu(KnownApp app, Button? beside = null)
    {
        var menu = new Flyout(this, 244);
        menu.Title(app.Name);
        menu.Item("\uE8A7", T("Buka"), () => Open(app));
        if (PinOf(app) is { } pin)
        {
            menu.Item("\uE77A", T("Lepas sematan"), () => Pins(pins => pins.Where(p => p.Target != pin.Target)));
            if (Array.FindIndex(Settings.StartPins, p => p.Target == pin.Target) > 0) menu.Item("\uE72B", T("Pindah ke depan"), () => Pins(pins => [pin, .. pins.Where(p => p.Target != pin.Target)]));
        }
        else menu.Item("\uE718", T("Sematkan"), () => Pins(pins => [.. pins, DockActions.PinOf(app)]));
        if (Settings.DockOn && Settings.DockItems.All(i => i.Target != app.Target)) menu.Item("\uE90E", T("Sematkan di Dock"), () => _host.Actions.Pin(app));
        if (app.Path.Length > 0) menu.Item("\uE838", T("Buka lokasi berkas"), () => { Dismiss(false); Shell.Open("explorer.exe", $"/select,\"{app.Path}\""); });
        menu.Item("\uE74D", T("Copot aplikasi"), () => { Dismiss(false); Shell.Open("ms-settings:appsfeatures"); });
        if (beside is null) menu.OpenAtMouse(); else menu.OpenBeside(Native.AreaIn(beside, this), false);

        void Pins(Func<DockItem[], IEnumerable<DockItem>> change)
        {
            App.Settings.Update(s => s.StartPins = [.. change(s.StartPins)]);
            PinsChanged();
        }
    }

    private async void Load(Image image, KnownApp app, double size, string custom) => image.Source = await DockIcons.GetAsync(app.Target, app.Name, custom, Settings.DockIconFolder, (int)Math.Ceiling(size * Math.Max(1.25, _dpi)));

    internal static string KindName(AppKind kind) => kind switch
    {
        AppKind.Work => T("Kerja"), AppKind.Creative => T("Kreatif"), AppKind.Developer => T("Developer"), AppKind.Internet => T("Internet"), AppKind.Social => T("Sosial"),
        AppKind.Entertainment => T("Hiburan"), AppKind.Games => T("Game"), AppKind.Utilities => T("Utilitas"), _ => T("Lainnya"),
    };

    // ---- Keyboard ----

    private void OnKey(object sender, KeyEventArgs e) => e.Handled = Press(e.Key, Keyboard.Modifiers);

    /// <returns>Benar bila tombolnya sudah dipakai di sini.</returns>
    internal bool Press(Key key, ModifierKeys held = ModifierKeys.None)
    {
        if (Flyout.On(this) is { } menu)
        {
            if (key != Key.Escape) return false;
            menu.Close();
            return true;
        }
        bool typing = Box.IsKeyboardFocused;
        switch (key)
        {
            case Key.Escape:
                if (Box.Text.Length > 0) { Box.Text = ""; Box.Focus(); }
                else if (_show == Mode.Apps) Back();
                else Dismiss(true);
                return true;
            case Key.Down when typing && _show == Mode.Bar: ShowApps(); return true;
            case Key.Down when typing && _show == Mode.Apps: _grid.MoveFocus(new TraversalRequest(FocusNavigationDirection.First)); return true;
            case Key.Down or Key.Up when typing && _show == Mode.Results: _results.Move(key == Key.Down ? 1 : -1); return true;
            case Key.Enter when typing && _show == Mode.Results:
                if (held == ModifierKeys.Control) _results.Reveal(); else if (_results.Selected is { } hit) Run(hit);
                return true;
            case Key.Enter when typing && _show == Mode.Apps && _first is { } app: Dismiss(false); Shell.Open(app.Target); return true;
            case Key.Right when typing && held == ModifierKeys.None && Box.SelectionLength == 0 && Box.CaretIndex == Box.Text.Length && Completion is { } whole:
                Box.Text = whole;
                Box.CaretIndex = whole.Length;
                return true;
        }
        return false;
    }
}
