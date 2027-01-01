using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Lekuk.App.Ui;
using Lekuk.Core;
using Lekuk.Core.Search;

namespace Lekuk.App.Spotlight;

/// <summary>Hasil pencarian Spotlight: yang terbaik di atas, lalu kelompok menurut jenisnya, dengan rincian yang terpilih di sebelah kanan.</summary>
public sealed class SpotlightResults : Grid
{
    private const double TopRow = 58, RowHeight = 36, Heading = 32, Right = 292;

    private readonly AppServices _app;
    private readonly Window _owner;
    private readonly StackPanel _list = new() { Margin = new Thickness(12, 10, 6, 10) };
    private readonly ScrollViewer _scroll;
    private readonly SpotlightDetails _details;
    private readonly DispatcherTimer _files = new() { Interval = TimeSpan.FromMilliseconds(120) };
    private readonly HashSet<ResultKind> _open = [];
    private readonly List<(SearchResult Result, Button Row)> _rows = [];
    private IReadOnlyList<SearchResult> _quick = [], _found = [], _elsewhere = [];
    private SearchResult? _best;
    private int _at;
    private bool _moved;
    private Point? _pointer;

    public SpotlightResults(AppServices app, Window owner)
    {
        (_app, _owner) = (app, owner);
        ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(Right) });
        _scroll = new ScrollViewer { Content = _list, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, Focusable = false, Margin = new Thickness(0, 1, 4, 0) };
        _details = new(app);
        var line = new Border { Width = 1, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 14, 0, 14) };
        line.SetResourceReference(Border.BackgroundProperty, "Track");
        SetColumn(_details, 1);
        SetColumn(line, 1);
        Children.Add(_scroll);
        Children.Add(_details);
        Children.Add(line);
        // Kurs yang baru tiba langsung menggantikan baris yang menunggunya.
        app.Rates.Changed += () => { if (Query.Length > 0 && IsVisible) Search(Query); };
        _files.Tick += async (_, _) => { _files.Stop(); await FindFilesAsync(); };
        // Baris yang kebetulan muncul di bawah mouse yang diam tidak ikut terpilih.
        _list.MouseMove += (_, e) =>
        {
            var now = e.GetPosition(_owner);
            bool still = _pointer is not { } before || (now - before).Length < 1;
            _pointer = now;
            if (!still && _rows.FindIndex(r => r.Row.IsMouseOver) is var at and >= 0 && at != _at) Select(at, false);
        };
    }

    public string Query { get; private set; } = "";
    public SearchResult? Selected => _at < _rows.Count ? _rows[_at].Result : null;
    public IEnumerable<SearchResult> Shown => _rows.Select(r => r.Result);
    public double ActualScale { set => _details.ActualScale = value; }
    /// <summary>Tinggi yang dibutuhkan daftarnya.</summary>
    public double Wanted { get; private set; }
    /// <summary>Tinggi yang cukup untuk rincian di sebelah kanan.</summary>
    public double Least => _rows.Exists(r => r.Result.File.Length > 0) ? 388 : 320;
    /// <summary>Isi atau pilihannya berubah.</summary>
    public event Action? Changed;
    public Action<SearchResult> Chosen { get; init; } = _ => { };
    /// <summary>Cara menyematkan hasil ini di Dock; null bila tidak bisa.</summary>
    public Func<SearchResult, Action?> Pinned { get; init; } = _ => null;

    public async Task PrepareAsync()
    {
        try { await _app.Search.PrepareAsync(); }
        catch (Exception ex) when (ex is System.Runtime.InteropServices.COMException or InvalidCastException) { return; }
        if (Query.Length > 0) Search(Query);
    }

    public void Search(string text)
    {
        text = text.Trim();
        if (text != Query) { _open.Clear(); _moved = false; }
        Query = text;
        _files.Stop();
        _quick = Query.Length == 0 ? [] : _app.Search.Everything(Query);
        _elsewhere = Query.Length == 0 ? [] : [.. _app.Search.Elsewhere(Query).OrderBy(r => r.StaysOpen)]; // Enter mencari di web, bukan bertanya ke AI yang berbayar
        // Berkas dari ketikan sebelumnya hanya dipertahankan bila masih cocok, supaya Enter tidak membuka yang salah.
        bool files = Query.Length >= 2 && _app.Settings.Current.SearchFiles;
        _found = files ? [.. _found.Where(f => SearchRank.Score(f.Title, Query) > 0)] : [];
        if (files) _files.Start();
        _best = null;
        Build(null);
    }

    public void Stop() => _files.Stop();

    private async Task FindFilesAsync()
    {
        string query = Query;
        var found = await _app.Search.FilesAsync(query, 24);
        if (query != Query) return; // sudah mengetik yang lain
        var chosen = Selected;
        _found = found;
        // Yang sedang disorot tetap disorot walau berkas menyusul. Kecuali sejauh ini hanya ada "cari di web": berkasnya pasti lebih dicari.
        Build(chosen is { Kind: ResultKind.Web } && !_moved ? null : chosen);
    }

    private void Build(SearchResult? keep)
    {
        SearchResult[] all = [.. _quick, .. _found.Where(f => _quick.All(q => q.IconPath is null || q.IconPath != f.IconPath)), .. _elsewhere];
        var groups = ResultGroups.Build(all, r => r.Kind, r => r.Score, _open, _best is { } old ? all.FirstOrDefault(r => Same(r, old)) : null);
        _best = groups is [{ Kind: null } top, ..] ? top.Items[0] : null;
        _list.Children.Clear();
        _rows.Clear();
        double tall = 24;
        foreach (var group in groups)
        {
            if (group.Kind is { } kind) { _list.Children.Add(Head(kind, group)); tall += Heading; }
            foreach (var result in group.Items)
            {
                var row = group.Kind is null ? Top(result) : Row(result);
                tall += group.Kind is null ? TopRow : RowHeight;
                _rows.Add((result, row));
                _list.Children.Add(row);
            }
        }
        Wanted = tall;
        _at = 0;
        int at = keep is null ? 0 : Math.Max(0, _rows.FindIndex(r => Same(r.Result, keep)));
        if (keep is null) _scroll.ScrollToTop();
        Select(at, keep is not null);
    }

    private static bool Same(SearchResult a, SearchResult b) => ReferenceEquals(a, b) || (a.Kind, a.Title, a.IconPath, a.Detail) == (b.Kind, b.Title, b.IconPath, b.Detail);

    private DockPanel Head(ResultKind kind, ResultGroup<SearchResult> group)
    {
        var head = new DockPanel { Height = Heading, LastChildFill = true };
        if (group.Hidden > 0)
        {
            var more = Make.Clickable(Make.Text(T("Tampilkan lainnya"), "Dim", 12), () => { _open.Add(kind); Build(Selected); });
            (more.Focusable, more.Padding, more.Height, more.VerticalAlignment, more.Margin) = (false, new Thickness(8, 0, 8, 0), 24, VerticalAlignment.Bottom, new Thickness(0, 0, 0, 2));
            DockPanel.SetDock(more, Dock.Right);
            head.Children.Add(more);
        }
        var title = Make.Text(NameOf(kind), "Dim", 12.5);
        (title.FontWeight, title.VerticalAlignment, title.Margin) = (FontWeights.SemiBold, VerticalAlignment.Bottom, new Thickness(10, 0, 0, 6));
        head.Children.Add(title);
        return head;
    }

    private static string NameOf(ResultKind kind) => kind switch
    {
        ResultKind.Answer => T("Jawaban"), ResultKind.Command => T("Perintah"), ResultKind.App => T("Aplikasi lain"), ResultKind.Setting => T("Pengaturan Windows"),
        ResultKind.Page => "KCG Notch", ResultKind.Folder => T("Folder"), ResultKind.File => T("Berkas"), _ => T("Di web"),
    };

    private Button Top(SearchResult result)
    {
        var title = new TextBlock { Text = result.Title, FontSize = 15.5, FontWeight = FontWeights.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis }.Own();
        var detail = Make.Text(result.Detail, "Dim", 12.5);
        (detail.TextTrimming, detail.Margin) = (TextTrimming.CharacterEllipsis, new Thickness(0, 2, 0, 0));
        return Line(result, 34, new StackPanel { VerticalAlignment = VerticalAlignment.Center, Children = { title, detail } }, TopRow);
    }

    private Button Row(SearchResult result)
    {
        var title = new TextBlock { Text = result.Title, FontSize = 14, TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center }.Own();
        if (result.Kind is not (ResultKind.File or ResultKind.Folder or ResultKind.Page)) return Line(result, 22, title, RowHeight);
        // Berkas bernama sama dibedakan dari foldernya; halaman dan pengaturan KCG Notch dari keterangannya.
        var place = Make.Text(result.Kind != ResultKind.Page && System.IO.Path.GetFileName(result.Detail) is { Length: > 0 } folder ? folder : result.Detail, "Dim", 12);
        (place.MaxWidth, place.TextTrimming, place.Margin) = (150, TextTrimming.CharacterEllipsis, new Thickness(10, 0, 0, 0));
        var line = new DockPanel();
        DockPanel.SetDock(place, Dock.Right);
        line.Children.Add(place);
        line.Children.Add(title);
        return Line(result, 22, line, RowHeight);
    }

    private Button Line(SearchResult result, double size, FrameworkElement text, double height)
    {
        var icon = IconOf(result, size);
        (icon.Width, icon.Margin) = (size, new Thickness(0, 0, size > 30 ? 13 : 11, 0));
        var line = new DockPanel { Children = { icon, text } };
        var row = Make.Clickable(line, () => Chosen(result), "RowButton");
        (row.Height, row.Focusable, row.Padding) = (height, false, new Thickness(10, 0, 10, 0));
        AutomationProperties.SetName(row, $"{result.Title}, {result.Detail}");
        return row;
    }

    internal static FrameworkElement IconOf(SearchResult result, double size)
    {
        if (result.IconPath is not { } path) return Make.Glyph(result.Glyph, size * 0.78);
        var image = new Image { Width = size, Height = size };
        RenderOptions.SetBitmapScalingMode(image, BitmapScalingMode.HighQuality);
        Make.LoadIcon(image, path, size > 30 ? 96 : 48);
        return image;
    }

    public void Move(int step)
    {
        if (_rows.Count == 0) return;
        _moved = true;
        Select((_at + step + _rows.Count) % _rows.Count, true);
        // Fokusnya tetap di kolom ketik, jadi pembaca layar diberi tahu mana yang terpilih.
        if (Keyboard.FocusedElement is UIElement field)
            System.Windows.Automation.Peers.UIElementAutomationPeer.FromElement(field)?.RaiseNotificationEvent(AutomationNotificationKind.Other,
                AutomationNotificationProcessing.ImportantMostRecent, AutomationProperties.GetName(_rows[_at].Row), "lekuk-pilihan");
    }

    private void Select(int at, bool reveal)
    {
        if (_at < _rows.Count) _rows[_at].Row.ClearValue(BackgroundProperty);
        _at = at;
        if (Selected is not { } result) { Changed?.Invoke(); return; }
        var row = _rows[at].Row;
        row.SetResourceReference(BackgroundProperty, "Soft");
        if (reveal) { if (at == 0) _scroll.ScrollToTop(); else row.BringIntoView(); }
        _details.Show(result, Chosen, Pinned(result));
        Changed?.Invoke();
    }

    /// <summary>Menunjukkan berkas yang terpilih di File Explorer.</summary>
    public void Reveal() { if (Selected is { } result) _details.Reveal(result, Chosen); }
}
