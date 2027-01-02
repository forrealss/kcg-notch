using System.Runtime.InteropServices;

namespace Lekuk.Platform;

/// <summary>Jendela aplikasi di desktop ini, dibaca lewat standar EWMH.</summary>
public sealed class AppWindows
{
    private readonly Dictionary<nint, (int Process, string Id, string Path)> _known = [];

    public List<AppWindow> Read()
    {
        var found = new List<AppWindow>();
        var seen = new HashSet<nint>();
        foreach (nint window in Front())
        {
            if (!IsTaskbarWindow(window) || TitleOf(window) is not { Length: > 0 } title) continue;
            seen.Add(window);
            int process = ProcessOf(window);
            if (!_known.TryGetValue(window, out var identity) || identity.Process != process) _known[window] = identity = Identify(window, process);
            found.Add(new(window, identity.Id, identity.Path, title, IsMinimized(window), MonitorOf(window)));
        }
        foreach (nint gone in _known.Keys.Where(k => !seen.Contains(k)).ToList()) _known.Remove(gone);
        return found;
    }

    /// <summary>Semua jendela yang dikelola, yang terdepan lebih dulu.</summary>
    internal static IEnumerable<nint> Front()
    {
        var stacked = X11.Longs(X11.Root, "_NET_CLIENT_LIST_STACKING");
        return (stacked.Length > 0 ? stacked : X11.Longs(X11.Root, "_NET_CLIENT_LIST")).Reverse();
    }

    public static List<ScreenRect> VisibleOn(string monitor, int most) =>
        [.. Front().Where(w => IsTaskbarWindow(w) && !IsMinimized(w) && MonitorOf(w) == monitor).Select(Bounds).Where(b => b is { Width: > 120, Height: > 120 }).Take(most)];

    public static bool IsTaskbarWindow(nint hwnd)
    {
        if (hwnd <= 0 || !X11.Attributes((nuint)hwnd, out _)) return false;
        var states = X11.Longs((nuint)hwnd, "_NET_WM_STATE");
        if (states.Contains((nint)X11.Atom("_NET_WM_STATE_SKIP_TASKBAR"))) return false;
        var types = X11.Longs((nuint)hwnd, "_NET_WM_WINDOW_TYPE");
        if (types.Length > 0 && !types.Contains((nint)X11.Atom("_NET_WM_WINDOW_TYPE_NORMAL")) && !types.Contains((nint)X11.Atom("_NET_WM_WINDOW_TYPE_DIALOG"))) return false;
        // Hanya ruang kerja yang sedang tampil; -1 berarti ada di semuanya.
        long desktop = X11.Longs((nuint)hwnd, "_NET_WM_DESKTOP").FirstOrDefault(-1), current = X11.Longs(X11.Root, "_NET_CURRENT_DESKTOP").FirstOrDefault(-1);
        return desktop == current || current == -1 || (desktop & 0xFFFFFFFF) == 0xFFFFFFFF;
    }

    public static nint OwnerOf(nint hwnd)
    {
        for (int i = 0; i < 8 && hwnd > 0 && X11.Longs((nuint)hwnd, "WM_TRANSIENT_FOR").FirstOrDefault() is > 0 and var owner && owner != (nint)X11.Root; i++) hwnd = owner;
        return hwnd;
    }

    public static void Activate(nint hwnd) => OverlayWindow.Activate(hwnd);
    public static void Minimize(nint hwnd) { if (X11.IsReady && hwnd > 0) lock (X11.Lock) { _ = X11.XIconifyWindow(X11.Display, (nuint)hwnd, X11.XDefaultScreen(X11.Display)); _ = X11.XFlush(X11.Display); } }
    public static void Maximize(nint hwnd) => State(hwnd, 2, "_NET_WM_STATE_MAXIMIZED_VERT", "_NET_WM_STATE_MAXIMIZED_HORZ");
    public static bool IsMaximized(nint hwnd) => X11.Has((nuint)hwnd, "_NET_WM_STATE", "_NET_WM_STATE_MAXIMIZED_VERT") && X11.Has((nuint)hwnd, "_NET_WM_STATE", "_NET_WM_STATE_MAXIMIZED_HORZ");
    public static bool IsTopmost(nint hwnd) => hwnd > 0 && X11.Has((nuint)hwnd, "_NET_WM_STATE", "_NET_WM_STATE_ABOVE");
    public static void SetTopmost(nint hwnd, bool on) => State(hwnd, on ? 1 : 0, "_NET_WM_STATE_ABOVE");

    /// <param name="action">0 mematikan, 1 menyalakan, 2 membalik.</param>
    internal static void State(nint hwnd, int action, string first, string? second = null)
    {
        if (hwnd > 0 && X11.IsReady) X11.Ask((nuint)hwnd, "_NET_WM_STATE", action, (nint)X11.Atom(first), second is null ? 0 : (nint)X11.Atom(second), 2);
    }

    public static void Snap(nint hwnd, bool left)
    {
        if (!X11.IsReady || hwnd <= 0) return;
        string monitor = MonitorOf(hwnd);
        if (DisplayInfo.WorkAreas().FirstOrDefault(w => w.Device == monitor) is not { Width: > 0 } area) return;
        State(hwnd, 0, "_NET_WM_STATE_MAXIMIZED_VERT", "_NET_WM_STATE_MAXIMIZED_HORZ");
        var frame = X11.Longs((nuint)hwnd, "_NET_FRAME_EXTENTS") is { Length: 4 } f ? f : new nint[4];
        int half = area.Width / 2;
        // Sumbernya 2 (panel), dengan x, y, lebar, dan tinggi ikut dikirim. Ukurannya tanpa bingkai.
        X11.Ask((nuint)hwnd, "_NET_MOVERESIZE_WINDOW", 0x2F01, left ? area.Left : area.Left + half, area.Top, half - frame[0] - frame[1], area.Height - frame[2] - frame[3]);
    }

    public static bool IsMinimized(nint hwnd) => hwnd > 0 && X11.Has((nuint)hwnd, "_NET_WM_STATE", "_NET_WM_STATE_HIDDEN");
    public static bool Exists(nint hwnd) => hwnd > 0 && X11.Attributes((nuint)hwnd, out _);
    public static bool IsShown(nint hwnd) => hwnd > 0 && X11.Attributes((nuint)hwnd, out var a) && a.MapState == 2 && !IsMinimized(hwnd);

    public static void HandBack(nint before) => OverlayWindow.Activate(IsShown(before) ? before : Front().FirstOrDefault(w => !IsMinimized(w) && IsTaskbarWindow(w) && ProcessOf(w) != Environment.ProcessId));

    public static bool Close(nint hwnd) { if (hwnd > 0) X11.Ask((nuint)hwnd, "_NET_CLOSE_WINDOW", 0, 2); return true; }

    public static ScreenRect Bounds(nint hwnd)
    {
        if (hwnd <= 0 || !X11.Attributes((nuint)hwnd, out var a)) return default;
        var (x, y) = X11.Origin((nuint)hwnd);
        var frame = X11.Longs((nuint)hwnd, "_NET_FRAME_EXTENTS") is { Length: 4 } f ? f : new nint[4];
        // Aplikasi GTK menggambar bayangannya sendiri di dalam jendelanya.
        var shadow = X11.Longs((nuint)hwnd, "_GTK_FRAME_EXTENTS") is { Length: 4 } g ? g : new nint[4];
        int l = (int)(shadow[0] - frame[0]), r = (int)(shadow[1] - frame[1]), t = (int)(shadow[2] - frame[2]), b = (int)(shadow[3] - frame[3]);
        return new(x + l, y + t, a.Width - l - r, a.Height - t - b);
    }

    public static string TitleOf(nint hwnd) => hwnd <= 0 ? "" : X11.Text((nuint)hwnd, "_NET_WM_NAME") is { Length: > 0 } name ? name : X11.Text((nuint)hwnd, "WM_NAME");

    public static (string Id, string Path) IdentityOf(nint hwnd)
    {
        var (_, id, path) = Identify(hwnd, ProcessOf(hwnd));
        return (id, path);
    }

    internal static int ProcessOf(nint hwnd) => hwnd <= 0 ? 0 : (int)X11.Longs((nuint)hwnd, "_NET_WM_PID").FirstOrDefault();

    /// <summary>Dua nama di WM_CLASS: nama program dan nama kelasnya.</summary>
    internal static string[] ClassesOf(nint hwnd) => hwnd <= 0 ? [] : X11.Text((nuint)hwnd, "WM_CLASS").Split('\0', StringSplitOptions.RemoveEmptyEntries);

    private static (int, string, string) Identify(nint hwnd, int process)
    {
        string path = "";
        try { if (process > 0) path = File.ResolveLinkTarget($"/proc/{process}/exe", false)?.FullName ?? ""; }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        return (process, DesktopFiles.IdOf(ClassesOf(hwnd), path), path);
    }

    private static string MonitorOf(nint hwnd)
    {
        var place = Bounds(hwnd);
        return DisplayInfo.At(place.Left + place.Width / 2, place.Top + place.Height / 2).Device;
    }
}

public static class OverlayWindow
{
    private static readonly HashSet<nint> Quiet = [], Through = [];

    /// <summary>Jendela tidak merebut fokus dan tidak muncul di daftar jendela.</summary>
    public static void MakeOverlay(nint hwnd)
    {
        if (hwnd <= 0 || !X11.IsReady) return;
        // Jenis Dock tetap di atas dan tidak pernah diberi bingkai atau animasi oleh pengelola jendela mana pun.
        X11.SetAtoms((nuint)hwnd, "_NET_WM_WINDOW_TYPE", "_NET_WM_WINDOW_TYPE_DOCK");
        SetToolWindow(hwnd);
        SetActivatable(hwnd, false);
    }

    public static void SetToolWindow(nint hwnd)
    {
        if (hwnd <= 0 || !X11.IsReady) return;
        if (X11.Attributes((nuint)hwnd, out var a) && a.MapState != 0)
        {
            AppWindows.State(hwnd, 1, "_NET_WM_STATE_SKIP_TASKBAR", "_NET_WM_STATE_SKIP_PAGER");
            AppWindows.State(hwnd, 1, "_NET_WM_STATE_STICKY");
        }
        else X11.SetAtoms((nuint)hwnd, "_NET_WM_STATE", [.. States(hwnd).Union(["_NET_WM_STATE_SKIP_TASKBAR", "_NET_WM_STATE_SKIP_PAGER", "_NET_WM_STATE_STICKY"])]);
        X11.SetNumbers((nuint)hwnd, "_NET_WM_DESKTOP", unchecked((nint)0xFFFFFFFF));
    }

    private static IEnumerable<string> States(nint hwnd) => new[] { "_NET_WM_STATE_ABOVE", "_NET_WM_STATE_BELOW" }.Where(s => X11.Has((nuint)hwnd, "_NET_WM_STATE", s));

    public static void SetActivatable(nint hwnd, bool value)
    {
        if (hwnd <= 0) return;
        lock (Quiet) { if (value) Quiet.Remove(hwnd); else Quiet.Add(hwnd); }
        // WM_HINTS: hanya bagian "menerima fokus" yang diisi.
        X11.SetNumbers((nuint)hwnd, "WM_HINTS", 1, value ? 1 : 0, 0, 0, 0, 0, 0, 0, 0);
        X11.SetNumbers((nuint)hwnd, "_NET_WM_USER_TIME", value ? 1 : 0);
    }

    public static bool IsActivatable(nint hwnd) { lock (Quiet) return !Quiet.Contains(hwnd); }

    public static void SetClickThrough(nint hwnd, bool value)
    {
        ScreenRect[]? parts;
        lock (Through) { if (value) Through.Add(hwnd); else Through.Remove(hwnd); parts = value ? [] : Shapes.GetValueOrDefault(hwnd); }
        Cut(hwnd, ShapeInput, parts);
    }

    private const int ShapeBounding = 0, ShapeInput = 2;
    private static readonly Dictionary<nint, ScreenRect[]> Shapes = [];

    /// <summary>Hanya bagian ini yang menerima mouse, dalam piksel dari sudut kiri atas jendela. Sisanya diteruskan ke jendela di bawahnya.</summary>
    /// <param name="cut">Jendelanya ikut dipotong, untuk layar tanpa compositor.</param>
    public static void Shape(nint hwnd, ScreenRect[] parts, bool cut)
    {
        bool through;
        lock (Through) (Shapes[hwnd], through) = (parts, Through.Contains(hwnd));
        Cut(hwnd, ShapeBounding, cut ? parts : null);
        Cut(hwnd, ShapeInput, through ? [] : parts);
    }

    /// <param name="parts">Null mengembalikan bentuk utuhnya.</param>
    private static unsafe void Cut(nint hwnd, int kind, ScreenRect[]? parts)
    {
        if (hwnd <= 0 || !X11.IsReady) return;
        try
        {
            var made = (parts ?? []).Select(p => new X11.Rectangle { X = (short)p.Left, Y = (short)p.Top, Width = (ushort)p.Width, Height = (ushort)p.Height }).ToArray();
            lock (X11.Lock)
                fixed (X11.Rectangle* first = made)
                {
                    nuint region = parts is null ? 0 : X11.XFixesCreateRegion(X11.Display, first, made.Length);
                    X11.XFixesSetWindowShapeRegion(X11.Display, (nuint)hwnd, kind, 0, 0, region);
                    if (region != 0) X11.XFixesDestroyRegion(X11.Display, region);
                    _ = X11.XFlush(X11.Display);
                }
        }
        catch (Exception ex) when (ex is DllNotFoundException or EntryPointNotFoundException) { }
    }

    public static bool IsClickThrough(nint hwnd) { lock (Through) return Through.Contains(hwnd); }

    public static void MoveTopmost(nint hwnd, int x, int y)
    {
        Move(hwnd, x, y);
        if (!AppWindows.IsTopmost(hwnd)) SetTopmost(hwnd, true);
    }

    /// <summary>Memindahkan jendela milik aplikasi ini lewat penggambarnya, yang juga menandai letaknya sebagai disengaja. Tanpa tanda itu, pengelola jendela memilih tempat sendiri saat jendelanya muncul.</summary>
    public static Func<nint, int, int, bool> Own { get; set; } = (_, _, _) => false;

    public static void Move(nint hwnd, int x, int y)
    {
        if (hwnd <= 0 || !X11.IsReady || Own(hwnd, x, y)) return;
        lock (X11.Lock)
        {
            _ = X11.XMoveWindow(X11.Display, (nuint)hwnd, x, y);
            _ = X11.XFlush(X11.Display);
        }
    }

    public static (int X, int Y) Position(nint hwnd) => hwnd > 0 ? X11.Origin((nuint)hwnd) : default;
    public static void SetTopmost(nint hwnd, bool on)
    {
        if (hwnd <= 0 || !X11.IsReady) return;
        if (X11.Attributes((nuint)hwnd, out var a) && a.MapState != 0) AppWindows.SetTopmost(hwnd, on);
        else X11.SetAtoms((nuint)hwnd, "_NET_WM_STATE", [.. AllStates(hwnd).Where(s => s != "_NET_WM_STATE_ABOVE"), .. on ? new[] { "_NET_WM_STATE_ABOVE" } : []]);
    }

    private static IEnumerable<string> AllStates(nint hwnd) =>
        new[] { "_NET_WM_STATE_ABOVE", "_NET_WM_STATE_BELOW", "_NET_WM_STATE_SKIP_TASKBAR", "_NET_WM_STATE_SKIP_PAGER", "_NET_WM_STATE_STICKY" }.Where(s => X11.Has((nuint)hwnd, "_NET_WM_STATE", s));

    public static void SetLowestTopmost(nint hwnd) => SetTopmost(hwnd, true);
    public static void PlaceBelow(nint hwnd, nint above)
    {
        if (hwnd <= 0 || above <= 0 || !X11.IsReady) return;
        X11.Ask((nuint)hwnd, "_NET_RESTACK_WINDOW", 2, above, 1);
    }

    private static readonly object TieLock = new();
    private static (nint Below, nint Above) _tie;

    /// <summary>
    /// Menjaga jendela ini selalu di belakang jendela lain. GNOME menaikkan jendela jenis Dock setiap kali disentuh mouse, jadi menurunkannya
    /// sesudah itu selalu terlambat. Yang dijaga hanya satu pasang: bar atas dan notch.
    /// </summary>
    /// <param name="above">0 melepasnya.</param>
    public static void KeepBelow(nint hwnd, nint above)
    {
        if (hwnd <= 0 || !X11.IsReady) return;
        lock (TieLock)
        {
            if (above <= 0)
            {
                if (_tie.Below != hwnd) return;
                if (IsTied()) X11.Delete((nuint)_tie.Above, "WM_TRANSIENT_FOR");
                _tie = default;
                return;
            }
            _tie = (hwnd, above);
        }
        Tie();
    }

    private static bool IsTied() => X11.Longs((nuint)_tie.Above, "WM_TRANSIENT_FOR").FirstOrDefault() == _tie.Below;

    /// <summary>
    /// Jendela yang menginduk ke jendela lain selalu ditumpuk di atas induknya. Pengelola jendela melupakan induk yang sempat disembunyikan,
    /// jadi ini diperiksa lagi setiap kali daftar atau urutan jendela berubah.
    /// </summary>
    internal static void Tie()
    {
        lock (TieLock)
        {
            if (_tie.Below <= 0) return;
            nint[] order = X11.Longs(X11.Root, "_NET_CLIENT_LIST_STACKING");
            int below = Array.IndexOf(order, _tie.Below), above = Array.IndexOf(order, _tie.Above);
            bool tied = IsTied(), right = above > below;
            if (below >= 0 && above >= 0)
            {
                // Desktop lain yang urutannya sudah benar dibiarkan.
                if (right && (tied || !TopPanel.IsGnome)) return;
                if (!tied) { X11.SetWindow((nuint)_tie.Above, "WM_TRANSIENT_FOR", (nuint)_tie.Below); return; }
            }
            if (!tied) return;
            X11.Delete((nuint)_tie.Above, "WM_TRANSIENT_FOR");
            if (below < 0 || above < 0) return;
        }
        // Nilai yang sama tidak dibaca ulang, jadi pengelola jendela diberi waktu melihat ikatannya lepas dulu.
        _ = Task.Delay(50).ContinueWith(static _ => Tie(), TaskScheduler.Default);
    }

    public static bool IsAbove(nint hwnd, nint other)
    {
        foreach (nint window in AppWindows.Front()) if (window == hwnd) return true; else if (window == other) return false;
        return false;
    }

    public static void SendToBottom(nint hwnd)
    {
        if (hwnd <= 0 || !X11.IsReady) return;
        AppWindows.State(hwnd, 1, "_NET_WM_STATE_BELOW");
        lock (X11.Lock) { _ = X11.XLowerWindow(X11.Display, (nuint)hwnd); _ = X11.XFlush(X11.Display); }
    }

    /// <summary>Di Linux pengelola jendela yang menjaganya, lewat penanda "selalu di bawah".</summary>
    public static void KeepAtBottom(nint windowPos) { }
    public static void RoundCorners(nint hwnd) { }
    /// <summary>Bingkai jendela digambar pengelola jendela; yang bisa diminta hanya terang atau gelapnya.</summary>
    public static void SetTitleBar(nint hwnd, bool dark, Core.Rgb? background, Core.Rgb? text, Core.Rgb? border)
    {
        if (hwnd <= 0 || !X11.IsReady) return;
        byte[] name = System.Text.Encoding.UTF8.GetBytes(dark ? "dark" : "light");
        lock (X11.Lock) { _ = XChangeProperty(X11.Display, (nuint)hwnd, X11.Atom("_GTK_THEME_VARIANT"), X11.Atom("UTF8_STRING"), 8, 0, name, name.Length); _ = X11.XFlush(X11.Display); }
    }

    /// <summary>Memesan ruang di tepi layar supaya jendela yang dimaksimalkan tidak menutupinya.</summary>
    internal static void Reserve(nint hwnd, params nint[] strut)
    {
        if (hwnd <= 0) return;
        X11.SetNumbers((nuint)hwnd, "_NET_WM_STRUT_PARTIAL", strut);
        X11.SetNumbers((nuint)hwnd, "_NET_WM_STRUT", strut[..4]);
    }

    public static nint Foreground() => X11.IsReady ? X11.Longs(X11.Root, "_NET_ACTIVE_WINDOW").FirstOrDefault() : 0;

    public static void Activate(nint hwnd)
    {
        if (hwnd <= 0 || !X11.IsReady) return;
        X11.Ask((nuint)hwnd, "_NET_ACTIVE_WINDOW", 2, 0, 0);
        // Jendela jenis Dock tidak diberi fokus oleh sebagian pengelola jendela, jadi diminta langsung.
        if (AppWindows.ProcessOf(hwnd) == Environment.ProcessId && X11.Attributes((nuint)hwnd, out var a) && a.MapState == 2)
            lock (X11.Lock) { _ = X11.XSetInputFocus(X11.Display, (nuint)hwnd, 1, 0); _ = X11.XFlush(X11.Display); }
    }

    [DllImport("libX11.so.6")] private static extern int XChangeProperty(nint display, nuint window, nuint property, nuint type, int format, int mode, byte[] data, int count);
}

public sealed class ForegroundWatch : IDisposable
{
    public ForegroundWatch()
    {
        Messages.Start();
        Messages.ActiveChanged += OnActive;
    }

    /// <summary>Dipanggil dari thread latar; pemakainya di Linux memindahkannya lewat <see cref="Post"/>.</summary>
    public event Action<nint>? Changed;

    /// <summary>Cara memanggil di thread tampilan, diisi aplikasi.</summary>
    public static Action<Action> Post { get; set; } = work => work();

    private void OnActive(nint window) => Post(() => Changed?.Invoke(window));

    /// <summary>Desktop dilaporkan dengan nama yang sama seperti di Windows.</summary>
    public static string ClassOf(nint hwnd) => IsDesktop(hwnd) ? "Progman" : AppWindows.ClassesOf(hwnd).LastOrDefault() ?? "";
    private static bool IsDesktop(nint hwnd) => hwnd == 0 || X11.IsReady && (hwnd == (nint)X11.Root || X11.Has((nuint)hwnd, "_NET_WM_WINDOW_TYPE", "_NET_WM_WINDOW_TYPE_DESKTOP"));

    public static bool IsOnDesktop(nint front) => IsDesktop(front) || AppWindows.IsTopmost(front) && AppWindows.ProcessOf(front) == Environment.ProcessId;
    public static bool IsBehindDesktop(nint window) => X11.IsReady && X11.Longs(X11.Root, "_NET_SHOWING_DESKTOP").FirstOrDefault() == 1 && !AppWindows.IsShown(window);
    public void Dispose() => Messages.ActiveChanged -= OnActive;
}

public static class DisplayInfo
{
    /// <summary>Skala tampilan menurut Avalonia; X11 sendiri tidak menyimpannya per monitor.</summary>
    public static Func<MonitorBounds, double> Scale { get; set; } = _ => 1;

    private static (long At, List<(MonitorBounds Place, bool Primary)> List)? _read;

    private static List<(MonitorBounds Place, bool Primary)> Read()
    {
        if (_read is { } known && Environment.TickCount64 - known.At < 2000) return known.List;
        var found = new List<(MonitorBounds, bool)>();
        if (X11.IsReady)
        {
            try
            {
                lock (X11.Lock)
                {
                    nint list = X11.XRRGetMonitors(X11.Display, X11.Root, 1, out int count);
                    for (int i = 0; i < count && list != 0; i++)
                    {
                        var m = Marshal.PtrToStructure<X11.MonitorInfo>(list + i * Marshal.SizeOf<X11.MonitorInfo>());
                        found.Add((new(m.X, m.Y, m.Width, m.Height, NameOf(m.Name)), m.Primary != 0));
                    }
                    if (list != 0) X11.XRRFreeMonitors(list);
                }
            }
            catch (Exception ex) when (ex is DllNotFoundException or EntryPointNotFoundException) { }
            if (found.Count == 0 && X11.Attributes(X11.Root, out var root)) found.Add((new(0, 0, root.Width, root.Height, "layar"), true));
        }
        if (found.Count == 0) found.Add((new(0, 0, 1920, 1080, "layar"), true));
        _read = (Environment.TickCount64, found);
        return found;
    }

    private static string NameOf(nuint atom)
    {
        nint text = XGetAtomName(X11.Display, atom);
        if (text == 0) return "layar";
        string name = Marshal.PtrToStringUTF8(text) ?? "layar";
        _ = X11.XFree(text);
        return name;
    }

    public static MonitorBounds Primary() => Read().OrderByDescending(m => m.Primary).First().Place;
    public static MonitorBounds Named(string device) => device.Length > 0 && All().FirstOrDefault(m => m.Device == device) is { Width: > 0 } found ? found : Primary();

    public static (int X, int Y) Cursor()
    {
        if (!X11.IsReady) return default;
        int x, y;
        lock (X11.Lock) _ = X11.XQueryPointer(X11.Display, X11.Root, out _, out _, out x, out y, out _, out _, out _);
        // Di Wayland letak dari X11 berhenti berubah begitu mouse berada di atas jendela Wayland.
        if (_edge is not { } edge || !edge.Near && At(x, y) is var m && y - m.Top >= m.Height / 10 || !X11.Attributes(X11.Root, out var root)) return (x, y);
        return ((int)(edge.X * root.Width), (int)(edge.Y * root.Height));
    }

    public static MonitorBounds AtCursor() { var (x, y) = Cursor(); return At(x, y); }
    internal static MonitorBounds At(int x, int y) => All().FirstOrDefault(m => x >= m.Left && y >= m.Top && x < m.Left + m.Width && y < m.Top + m.Height) is { Width: > 0 } found ? found : Primary();
    public static IReadOnlyList<MonitorBounds> All() => [.. Read().Select(m => m.Place)];

    public static IReadOnlyList<WorkArea> WorkAreas()
    {
        var whole = X11.Longs(X11.Root, "_NET_WORKAREA") is { Length: >= 4 } w ? w : null;
        // GNOME juga menyebutkannya per monitor.
        nint[] each = X11.Longs(X11.Root, "_GTK_WORKAREAS_D" + X11.Longs(X11.Root, "_NET_CURRENT_DESKTOP").FirstOrDefault());
        return [.. Read().Select(m =>
        {
            var p = m.Place;
            int left = p.Left, top = p.Top, right = p.Left + p.Width, bottom = p.Top + p.Height;
            for (int i = 0; i + 3 < each.Length; i += 4)
                if (each[i] >= p.Left && each[i + 1] >= p.Top && each[i] + each[i + 2] <= right && each[i + 1] + each[i + 3] <= bottom)
                    return new WorkArea(p.Device, (int)each[i], (int)each[i + 1], (int)each[i + 2], (int)each[i + 3], ScaleOf(p), m.Primary);
            // Satu area untuk semua monitor; hanya tepi yang bersinggungan yang berlaku untuk monitor ini.
            if (whole is not null) (left, top, right, bottom) = (Math.Max(left, (int)whole[0]), Math.Max(top, (int)whole[1]), Math.Min(right, (int)(whole[0] + whole[2])), Math.Min(bottom, (int)(whole[1] + whole[3])));
            if (right - left < p.Width / 2 || bottom - top < p.Height / 2) (left, top, right, bottom) = (p.Left, p.Top, p.Left + p.Width, p.Top + p.Height);
            return new WorkArea(p.Device, left, top, right - left, bottom - top, ScaleOf(p), m.Primary);
        })];
    }

    public static double ScaleOf(MonitorBounds monitor) => Scale(monitor);

    private static readonly Dictionary<string, int> Panels = [];
    private static readonly Dictionary<string, long> Held = [];

    /// <summary>Bar milik KCG Notch sendiri ikut mengurangi ruang yang dilaporkan desktop, jadi selama itu tinggi panelnya memakai yang terakhir diketahui.</summary>
    internal static void Hold(string device, bool on) { lock (Panels) Held[device] = on ? long.MaxValue : Environment.TickCount64 + 1500; }

    /// <summary>Panel GNOME sedang disembunyikan atas permintaan KCG Notch; lihat TopPanel.</summary>
    internal static bool IsPanelHidden { get; private set; }

    /// <param name="share">Tinggi panel yang kembali, sebagai bagian dari tinggi layar utama.</param>
    internal static void HidePanel(bool hidden, double share)
    {
        var main = Primary();
        lock (Panels)
        {
            IsPanelHidden = hidden;
            if (hidden) return;
            _edge = null;
            // Desktop baru melaporkan ruangnya sesaat kemudian, dan selama bar memesan tempat panelnya tidak terbaca dari sana.
            Panels.Clear(); // layar utamanya bisa sudah berganti selama panelnya tersembunyi
            Panels[main.Device] = share is > 0 and <= 0.125 ? (int)Math.Round(share * main.Height) : 0;
            Held[main.Device] = Math.Max(Held.GetValueOrDefault(main.Device), Environment.TickCount64 + 1500);
        }
    }

    private sealed record Edge(bool Near, double X, double Y);
    private static volatile Edge? _edge;

    /// <summary>Letak mouse menurut GNOME, sebagai bagian dari seluruh layar. Hanya dikabarkan di dekat tepi atas (sepersepuluh layar) dan saat meninggalkannya.</summary>
    internal static void PointAt(bool near, double x, double y) => _edge = new(near, x, y);

    /// <summary>
    /// Tepi teratas yang boleh dipakai notch dan bar: tepat di bawah panel desktop bila ada di atas, seperti di GNOME.
    /// Panel GNOME selalu digambar di atas jendela biasa, jadi notch di tepi layar akan tertutup.
    /// </summary>
    public static int TopOf(MonitorBounds monitor)
    {
        // Panel GNOME hanya ada satu, jadi selama ia tersembunyi tidak ada layar yang perlu menyisakan tempat.
        if (IsPanelHidden) return monitor.Top;
        lock (Panels)
        {
            if (Held.GetValueOrDefault(monitor.Device) <= Environment.TickCount64)
            {
                int panel = WorkAreas().FirstOrDefault(w => w.Device == monitor.Device) is { Width: > 0 } area ? area.Top - monitor.Top : 0;
                Panels[monitor.Device] = panel > 0 && panel <= monitor.Height / 8 ? panel : 0;
            }
            return monitor.Top + Panels.GetValueOrDefault(monitor.Device);
        }
    }

    public static void Forget() => _read = null;

    public static int RefreshRate(string device)
    {
        if (!X11.IsReady) return 60;
        try
        {
            lock (X11.Lock)
            {
                nint config = X11.XRRGetScreenInfo(X11.Display, X11.Root);
                if (config == 0) return 60;
                int rate = X11.XRRConfigCurrentRate(config);
                X11.XRRFreeScreenConfigInfo(config);
                return rate is >= 24 and <= 500 ? rate : 60;
            }
        }
        catch (Exception ex) when (ex is DllNotFoundException or EntryPointNotFoundException) { return 60; }
    }

    /// <summary>Jendela terdepan yang memenuhi monitor ini; 0 bila tidak ada.</summary>
    public static nint FullscreenWindow(MonitorBounds monitor)
    {
        foreach (nint window in AppWindows.Front())
        {
            if (!AppWindows.IsShown(window) || AppWindows.ProcessOf(window) == Environment.ProcessId) continue;
            var place = AppWindows.Bounds(window);
            if (place.Left + place.Width <= monitor.Left || place.Left >= monitor.Left + monitor.Width || place.Top + place.Height <= monitor.Top || place.Top >= monitor.Top + monitor.Height) continue;
            if (!AppWindows.IsTaskbarWindow(window)) continue;
            return X11.Has((nuint)window, "_NET_WM_STATE", "_NET_WM_STATE_FULLSCREEN") ? window : 0;
        }
        return 0;
    }

    public static bool IsForegroundFullscreen() => OverlayWindow.Foreground() is > 0 and var front && AppWindows.ProcessOf(front) != Environment.ProcessId && X11.Has((nuint)front, "_NET_WM_STATE", "_NET_WM_STATE_FULLSCREEN");

    [DllImport("libX11.so.6")] private static extern nint XGetAtomName(nint display, nuint atom);
}

/// <summary>Ruang di tepi layar untuk Dock dan bar atas.</summary>
public sealed class AppBar(nint hwnd)
{
    public static readonly int Message = 0xC002;
    public static readonly int ExplorerStarted = 0xC003;
    private bool _held;
    private string? _device;

    public ScreenRect Reserve(bool top, MonitorBounds monitor, int thickness, bool again = false)
    {
        _held = true;
        int shift = top ? DisplayInfo.TopOf(monitor) - monitor.Top : 0;
        if (top) DisplayInfo.Hold(_device = monitor.Device, true);
        int height = X11.Attributes(X11.Root, out var root) ? root.Height : monitor.Top + monitor.Height;
        // Ukurannya dihitung dari tepi seluruh layar, bukan dari monitornya.
        int from = top ? monitor.Top + shift + thickness : height - (monitor.Top + monitor.Height) + thickness;
        int start = monitor.Left, end = monitor.Left + monitor.Width - 1;
        OverlayWindow.Reserve(hwnd, 0, 0, top ? from : 0, top ? 0 : from, 0, 0, 0, 0, top ? start : 0, top ? end : 0, top ? 0 : start, top ? 0 : end);
        return new(monitor.Left, top ? monitor.Top + shift : monitor.Top + monitor.Height - thickness, monitor.Width, thickness);
    }

    public void Forget() => _held = false;
    public void Release()
    {
        if (_held) OverlayWindow.Reserve(hwnd, new nint[12]);
        if (_held && _device is not null) DisplayInfo.Hold(_device, false);
        _held = false;
    }
}

/// <summary>Menu aplikasi lain tidak bisa dibaca di Linux; tiap toolkit menggambarnya sendiri.</summary>
public static class AppMenus
{
    public static MenuEntry[] Top(nint window) => [];
    public static MenuEntry[] Open(nint window, nint submenu, int position) => [];
    public static bool Run(nint window, int command) => false;
}

/// <summary>Panel bawaan desktop tidak bisa disembunyikan dengan cara yang sama di semua desktop, jadi dibiarkan.</summary>
public static class Taskbar
{
    public static List<nint> Windows() => [];
    public static bool IsVisible => true;
    public static bool AutoHide => false;
    public static void Show(bool visible) { }
}

public sealed class TaskbarHider(string folder) : IDisposable
{
    public string Folder { get; } = folder;
    public bool IsHidden => false;
    public Task<string?> HideAsync() => Task.FromResult<string?>(null);
    public bool Reach(Func<bool> work) => work();
    public Task ShowAsync() => Task.CompletedTask;
    public void Keep() { }
    public void Dispose() { }
}

public static class TrayPanel
{
    public static bool IsOpen => false;
    public static bool WaitOpen(int milliseconds) => false;
    public static void MoveBeside(ScreenRect icon, bool above, bool animate = false) { }
}
