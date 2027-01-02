using System.Runtime.InteropServices;

namespace Lekuk.Platform;

/// <summary>
/// Kabar dari X11 dalam bentuk yang sama dengan pesan jendela di Windows, jadi layanan di Lekuk.App tidak perlu dibedakan.
/// Satu thread latar menunggu; saat tidak ada kejadian, tidak ada yang bekerja.
/// </summary>
public static class Messages
{
    private const int PropertyNotify = 28, ConfigureNotify = 22, KeyPress = 2, GenericEvent = 35, RawKeyPress = 13, RawKeyRelease = 14;
    private static readonly Dictionary<(int Code, uint Mask), (nint Window, int Id)> Keys = [];
    private static nint _display;
    private static nuint _root;
    private static int _raw, _clipboardEvent = -1;
    private static nint _rawWindow, _clipboardWindow, _shellWindow;
    private static bool _started;

    /// <summary>Jendela, pesan, dan dua isinya; dipanggil dari thread latar.</summary>
    public static event Action<nint, int, nint, nint>? Posted;

    /// <summary>Jendela aktif berganti.</summary>
    internal static event Action<nint>? ActiveChanged;

    /// <summary>Resolusi, susunan monitor, atau ruang yang dipesan panel desktop berubah. Dipanggil dari thread latar.</summary>
    public static event Action? LayoutChanged;

    /// <summary>Nomor buatan untuk penerima pesan yang tidak punya jendela di layar.</summary>
    public static nint NewReceiver() => (nint)Interlocked.Decrement(ref _next);
    private static long _next = -100;

    internal static void Post(nint window, int message, nint w = 0, nint l = 0) => Posted?.Invoke(window, message, w, l);

    /// <returns>Salah bila tidak ada X11.</returns>
    internal static bool Start()
    {
        lock (Keys)
        {
            if (_started) return _display != 0;
            _started = true;
            _display = X11.Open();
            if (_display == 0) return false;
            _root = X11.XDefaultRootWindow(_display);
            _ = X11.XSelectInput(_display, _root, 1 << 22 | 1 << 17); // perubahan properti dan ukuran layar
            try
            {
                if (X11.XFixesQueryExtension(_display, out int first, out _) != 0) _clipboardEvent = first;
                if (X11.XQueryExtension(_display, "XInputExtension", out _raw, out _, out _) == 0) _raw = 0;
            }
            catch (Exception ex) when (ex is DllNotFoundException or EntryPointNotFoundException) { }
            _ = X11.XFlush(_display);
            new Thread(Loop) { IsBackground = true, Name = "X11" }.Start();
            return true;
        }
    }

    private static unsafe void Loop()
    {
        nuint active = X11.Atom("_NET_ACTIVE_WINDOW"), list = X11.Atom("_NET_CLIENT_LIST"), order = X11.Atom("_NET_CLIENT_LIST_STACKING"), desktop = X11.Atom("_NET_CURRENT_DESKTOP"), area = X11.Atom("_NET_WORKAREA");
        nint[] space = X11.Longs(X11.Root, "_NET_WORKAREA");
        long* e = stackalloc long[32];
        nint last = 0;
        while (true)
        {
            _ = X11.XNextEvent(_display, e);
            int type = *(int*)e;
            if (type == PropertyNotify)
            {
                // XPropertyEvent: type, serial, send_event, display, window, atom, …
                nuint atom = (nuint)e[5];
                if (atom == active)
                {
                    nint now = OverlayWindow.Foreground();
                    if (now == last) continue;
                    last = now;
                    ActiveChanged?.Invoke(now);
                    if (_shellWindow != 0) Post(_shellWindow, ShellEvents.Message, ShellEvents.Activated, now);
                }
                else if (atom == area)
                {
                    // Sebagian pengelola jendela menulis ulang nilai yang sama.
                    nint[] now = X11.Longs(X11.Root, "_NET_WORKAREA");
                    if (now.AsSpan().SequenceEqual(space)) continue;
                    space = now;
                    LayoutChanged?.Invoke();
                }
                else if (atom == order) OverlayWindow.Tie();
                else if ((atom == list || atom == desktop) && _shellWindow != 0) Post(_shellWindow, ShellEvents.Message, ShellEvents.Created);
            }
            else if (type == ConfigureNotify) LayoutChanged?.Invoke();
            else if (type == KeyPress)
            {
                // XKeyEvent: … state dan keycode ada di dua int setelah koordinat.
                int* i = (int*)e;
                uint state = (uint)i[20];
                int code = i[21];
                (nint Window, int Id) found;
                lock (Keys) if (!Keys.TryGetValue((code, state & 0x4D), out found)) continue;
                Post(found.Window, GlobalKeys.Message, found.Id);
            }
            else if (type == GenericEvent)
            {
                // XGenericEventCookie: type, serial, send_event, display, extension(int), evtype(int), cookie, data
                int* i = (int*)e;
                if (i[8] != _raw || X11.XGetEventData(_display, e) == 0) continue;
                int kind = i[9];
                byte* data = (byte*)e[6];
                // XIRawEvent: type, serial, send_event, display, extension, evtype, time, deviceid, sourceid, detail
                int code = *(int*)(data + 56), flags = *(int*)(data + 60);
                X11.XFreeEventData(_display, e);
                if (kind is not (RawKeyPress or RawKeyRelease) || _rawWindow == 0 || (flags & 0x10000) != 0) continue;
                int key = KeyCodes.FromCode(_display, (byte)code);
                if (key != 0) Post(_rawWindow, RawKeys.Message, 0, key | (kind == RawKeyPress ? 0x10000 : 0));
            }
            else if (_clipboardEvent >= 0 && type == _clipboardEvent && _clipboardWindow != 0) Post(_clipboardWindow, ClipboardListener.Message);
        }
    }

    internal static bool Grab(nint window, int id, int code, uint mask)
    {
        if (!Start()) return false;
        lock (Keys)
        {
            if (Keys.ContainsKey((code, mask))) return false;
            int failed = 0;
            X11.ErrorHandler watch = (_, _) => { failed++; return 0; };
            // Caps Lock dan Num Lock yang menyala tidak boleh menggagalkan pintasan.
            foreach (uint extra in new uint[] { 0, 2, 0x10, 0x12 }) _ = X11.XGrabKey(X11.Display, code, mask | extra, X11.Root, 1, 1, 1);
            nint before = X11.XSetErrorHandler(watch);
            _ = X11.XSync(X11.Display, 0);
            if (before != 0) _ = XSetErrorHandler(before);
            GC.KeepAlive(watch);
            if (failed > 0) { Release(code, mask); return false; }
            Release(code, mask);
            // Genggamannya harus di sambungan yang sama dengan pembacanya.
            foreach (uint extra in new uint[] { 0, 2, 0x10, 0x12 }) _ = X11.XGrabKey(_display, code, mask | extra, _root, 1, 1, 1);
            _ = X11.XFlush(_display);
            Keys[(code, mask)] = (window, id);
            return true;
        }

        static void Release(int code, uint mask)
        {
            foreach (uint extra in new uint[] { 0, 2, 0x10, 0x12 }) _ = X11.XUngrabKey(X11.Display, code, mask | extra, X11.Root);
            _ = X11.XSync(X11.Display, 0);
        }
    }

    internal static void Ungrab(nint window, int id)
    {
        lock (Keys)
            foreach (var key in Keys.Where(k => k.Value == (window, id)).Select(k => k.Key).ToList())
            {
                foreach (uint extra in new uint[] { 0, 2, 0x10, 0x12 }) _ = X11.XUngrabKey(_display, key.Code, key.Mask | extra, _root);
                _ = X11.XFlush(_display);
                Keys.Remove(key);
            }
    }

    internal static unsafe bool WatchKeys(nint window)
    {
        _rawWindow = window;
        if (!Start() || _raw == 0) return false;
        try
        {
            int major = 2, minor = 2;
            if (X11.XIQueryVersion(_display, ref major, ref minor) != 0) return false;
            // XIEventMask: deviceid, panjang, penunjuk bitnya.
            byte* bits = stackalloc byte[4];
            *(int*)bits = 0;
            if (window != 0) { bits[RawKeyPress >> 3] |= 1 << (RawKeyPress & 7); bits[RawKeyRelease >> 3] |= 1 << (RawKeyRelease & 7); }
            long* mask = stackalloc long[2];
            ((int*)mask)[0] = 1; // semua papan ketik utama
            ((int*)mask)[1] = 4;
            mask[1] = (long)bits;
            _ = X11.XISelectEvents(_display, _root, mask, 1);
            _ = X11.XFlush(_display);
            return true;
        }
        catch (Exception ex) when (ex is DllNotFoundException or EntryPointNotFoundException) { return false; }
    }

    internal static bool WatchClipboard(nint window)
    {
        _clipboardWindow = window;
        if (window == 0 || !Start() || _clipboardEvent < 0) return window != 0 && _display != 0;
        X11.XFixesSelectSelectionInput(_display, _root, X11.Atom("CLIPBOARD"), 1);
        _ = X11.XFlush(_display);
        return true;
    }

    internal static bool WatchWindows(nint window)
    {
        _shellWindow = window;
        return Start();
    }

    [DllImport("libX11.so.6")] private static extern nint XSetErrorHandler(nint handler);
}

/// <summary>Kode tombol Windows, yang dipakai Core untuk menyimpan pintasan, ke dan dari simbol tombol X11.</summary>
internal static class KeyCodes
{
    private static readonly Dictionary<int, uint> Symbols = new()
    {
        [0x08] = 0xFF08, [0x09] = 0xFF09, [0x0D] = 0xFF0D, [0x13] = 0xFF13, [0x14] = 0xFFE5, [0x1B] = 0xFF1B, [0x20] = 0x20, [0x21] = 0xFF55, [0x22] = 0xFF56, [0x23] = 0xFF57, [0x24] = 0xFF50,
        [0x25] = 0xFF51, [0x26] = 0xFF52, [0x27] = 0xFF53, [0x28] = 0xFF54, [0x2C] = 0xFF61, [0x2D] = 0xFF63, [0x2E] = 0xFFFF, [0x5B] = 0xFFEB, [0x5C] = 0xFFEC, [0x10] = 0xFFE1, [0x11] = 0xFFE3, [0x12] = 0xFFE9,
        [0xA0] = 0xFFE1, [0xA1] = 0xFFE2, [0xA2] = 0xFFE3, [0xA3] = 0xFFE4, [0xA4] = 0xFFE9, [0xA5] = 0xFFEA, [0x6A] = 0xFFAA, [0x6B] = 0xFFAB, [0x6D] = 0xFFAD, [0x6E] = 0xFFAE, [0x6F] = 0xFFAF,
        [0xBA] = 0x3B, [0xBB] = 0x3D, [0xBC] = 0x2C, [0xBD] = 0x2D, [0xBE] = 0x2E, [0xBF] = 0x2F, [0xC0] = 0x60, [0xDB] = 0x5B, [0xDC] = 0x5C, [0xDD] = 0x5D, [0xDE] = 0x27,
        [0xAD] = 0x1008FF12, [0xAE] = 0x1008FF11, [0xAF] = 0x1008FF13, [0xB0] = 0x1008FF17, [0xB1] = 0x1008FF16, [0xB3] = 0x1008FF14,
    };
    private static readonly Dictionary<uint, int> Back = Symbols.GroupBy(p => p.Value).ToDictionary(g => g.Key, g => g.First().Key);

    internal static uint? Symbol(int key) => key switch
    {
        >= 0x30 and <= 0x39 => (uint)key,
        >= 0x41 and <= 0x5A => (uint)key + 32,
        >= 0x60 and <= 0x69 => (uint)(0xFFB0 + key - 0x60),
        >= 0x70 and <= 0x87 => (uint)(0xFFBE + key - 0x70),
        _ => Symbols.TryGetValue(key, out uint found) ? found : null,
    };

    internal static int FromSymbol(uint symbol) => symbol switch
    {
        >= 0x30 and <= 0x39 => (int)symbol,
        >= 0x61 and <= 0x7A => (int)symbol - 32,
        >= 0xFFB0 and <= 0xFFB9 => (int)symbol - 0xFFB0 + 0x60,
        >= 0xFFBE and <= 0xFFD5 => (int)symbol - 0xFFBE + 0x70,
        _ => Back.GetValueOrDefault(symbol),
    };

    internal static int ToCode(int key) => Symbol(key) is { } symbol && X11.IsReady ? X11.XKeysymToKeycode(X11.Display, symbol) : 0;
    internal static int FromCode(nint display, byte code) => FromSymbol((uint)X11.XkbKeycodeToKeysym(display, code, 0, 0));

    /// <summary>Alt 1, Ctrl 2, Shift 4, Win 8 menjadi bit X11.</summary>
    internal static uint Modifiers(uint windows) => ((windows & 1) != 0 ? 8u : 0) | ((windows & 2) != 0 ? 4u : 0) | ((windows & 4) != 0 ? 1u : 0) | ((windows & 8) != 0 ? 0x40u : 0);
}

public static class GlobalKeys
{
    public const int Message = 0x0312;
    public static bool Register(nint hwnd, int id, uint modifiers, uint key) => KeyCodes.ToCode((int)key) is > 0 and var code && Messages.Grab(hwnd, id, code, KeyCodes.Modifiers(modifiers));
    public static void Unregister(nint hwnd, int id) => Messages.Ungrab(hwnd, id);
}

/// <summary>Tombol yang ditekan di mana pun, tanpa menahannya dari aplikasi lain.</summary>
public static class RawKeys
{
    public const int Message = 0x00FF;
    public const int CapsLock = 0x14, Escape = 0x1B, Space = 0x20, PageUp = 0x21, Down = 0x28, LeftWindows = 0x5B, RightWindows = 0x5C;
    public const ushort Unassigned = 0xE8;
    public static bool Start(nint hwnd) => Messages.WatchKeys(hwnd);
    public static void Stop() => Messages.WatchKeys(0);
    public static bool Read(nint lParam, out int key, out bool down) { (key, down) = ((int)lParam & 0xFFFF, (lParam & 0x10000) != 0); return true; }
    public static bool IsCapsLockOn() { if (!X11.IsReady) return false; lock (X11.Lock) return X11.XkbGetIndicatorState(X11.Display, 0x100, out uint state) == 0 && (state & 1) != 0; }
    public static bool HasCombination() => (Mask() & 0xD) != 0;
    public static bool HasModifier() => (Mask() & 0x4D) != 0;
    internal static uint Mask() { if (!X11.IsReady) return 0; lock (X11.Lock) { _ = X11.XQueryPointer(X11.Display, X11.Root, out _, out _, out _, out _, out _, out _, out uint mask); return mask; } }
}

/// <summary>Tombol volume: di Linux digenggam lewat X11 selama KCG Notch mengambil alih.</summary>
public sealed class VolumeKeyHook : IDisposable
{
    public enum VolumeKey { Mute = 0xAD, Down = 0xAE, Up = 0xAF }

    private readonly nint _window = Messages.NewReceiver();
    private readonly Action<VolumeKey> _pressed;

    public VolumeKeyHook(Action<VolumeKey> pressed)
    {
        _pressed = pressed;
        Messages.Posted += OnMessage;
        IsActive = Enum.GetValues<VolumeKey>().Aggregate(false, (any, key) => GlobalKeys.Register(_window, (int)key, 0, (uint)key) || any);
    }

    public bool IsActive { get; }
    private void OnMessage(nint window, int message, nint w, nint l) { if (window == _window && message == GlobalKeys.Message) _pressed((VolumeKey)(int)w); }

    public void Dispose()
    {
        foreach (var key in Enum.GetValues<VolumeKey>()) GlobalKeys.Unregister(_window, (int)key);
        Messages.Posted -= OnMessage;
    }
}

public static class ClipboardListener
{
    public const int Message = 0x031D;
    /// <summary>Penanda yang dipasang pengelola sandi supaya isinya tidak dicatat.</summary>
    public static readonly string[] SecretFormats = ["x-kde-passwordManagerHint"];
    public const string HistoryFormat = "CanIncludeInClipboardHistory";
    public static bool Add(nint hwnd) => Messages.WatchClipboard(hwnd);
    public static void Remove(nint hwnd) => Messages.WatchClipboard(0);
}

public static class ShellEvents
{
    public const int Created = 1, Destroyed = 2, Activated = 4, MinimizeTarget = 5, Redraw = 6, Replaced = 13, MonitorChanged = 16, FullscreenActivated = 0x8004, Flash = 0x8006;
    public static readonly int Message = 0xC001;
    public static bool Start(nint hwnd) => Messages.WatchWindows(hwnd);
    public static void Stop(nint hwnd) => Messages.WatchWindows(0);
    // Animasi perkecil digambar pengelola jendela Linux sendiri; tujuannya diberikan lewat OverlayWindow.SetIconPlace.
    public static nint Minimizing(nint info) => 0;
    public static void Aim(nint info, ScreenRect place) { }
}

public static class InputSender
{
    public static void Paste() => Press(0x11, 0x56);

    public static void Press(params ushort[] keys)
    {
        if (!X11.IsReady) return;
        try
        {
            lock (X11.Lock)
            {
                uint[] codes = [.. keys.Select(k => (uint)KeyCodes.ToCode(k)).Where(c => c != 0)];
                foreach (uint code in codes) _ = X11.XTestFakeKeyEvent(X11.Display, code, 1, 0);
                foreach (uint code in codes.Reverse()) _ = X11.XTestFakeKeyEvent(X11.Display, code, 0, 0);
                _ = X11.XFlush(X11.Display);
            }
        }
        catch (Exception ex) when (ex is DllNotFoundException or EntryPointNotFoundException) { }
    }
}
