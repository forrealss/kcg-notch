using System.Runtime.InteropServices;
using System.Text;

namespace Lekuk.Platform;

/// <summary>Sambungan ke server X11, dipakai bersama semua pembaca jendela. Tanpa X11 semua fungsinya menjawab kosong.</summary>
internal static class X11
{
    internal static readonly object Lock = new();
    private static readonly Dictionary<string, nuint> Atoms = [];
    private static readonly ErrorHandler Ignore = (_, _) => 0;
    private static nint _display;
    private static bool _tried;

    /// <summary>0 bila tidak ada X11, misalnya saat pengujian di sistem lain.</summary>
    internal static nint Display
    {
        get
        {
            lock (Lock)
            {
                if (_tried) return _display;
                _tried = true;
                return _display = Open();
            }
        }
    }

    internal static bool IsReady => Display != 0;
    internal static nuint Root => IsReady ? XDefaultRootWindow(Display) : 0;

    internal static nint Open()
    {
        if (!OperatingSystem.IsLinux()) return 0;
        try
        {
            _ = XInitThreads();
            nint display = XOpenDisplay(null);
            // Jendela aplikasi lain bisa ditutup kapan saja; bawaan Xlib menghentikan seluruh program saat itu terjadi.
            if (display != 0) _ = XSetErrorHandler(Ignore);
            return display;
        }
        catch (Exception ex) when (ex is DllNotFoundException or EntryPointNotFoundException) { return 0; }
    }

    internal static nuint Atom(string name)
    {
        lock (Lock)
        {
            if (Atoms.TryGetValue(name, out nuint atom)) return atom;
            return Atoms[name] = XInternAtom(Display, name, 0);
        }
    }

    /// <summary>Isi properti berformat 32 bit; Xlib menyimpannya sebagai long.</summary>
    internal static nint[] Longs(nuint window, string property)
    {
        if (!IsReady) return [];
        lock (Lock)
        {
            if (XGetWindowProperty(Display, window, Atom(property), 0, 1 << 16, 0, 0, out _, out int format, out nuint count, out _, out nint data) != 0 || data == 0) return [];
            try
            {
                if (format != 32) return [];
                var values = new nint[(int)count];
                Marshal.Copy(data, values, 0, values.Length);
                return values;
            }
            finally { _ = XFree(data); }
        }
    }

    internal static byte[] Bytes(nuint window, string property)
    {
        if (!IsReady) return [];
        lock (Lock)
        {
            if (XGetWindowProperty(Display, window, Atom(property), 0, 1 << 18, 0, 0, out _, out int format, out nuint count, out _, out nint data) != 0 || data == 0) return [];
            try
            {
                if (format != 8) return [];
                var values = new byte[(int)count];
                Marshal.Copy(data, values, 0, values.Length);
                return values;
            }
            finally { _ = XFree(data); }
        }
    }

    internal static string Text(nuint window, string property) => Encoding.UTF8.GetString(Bytes(window, property)).TrimEnd('\0');
    internal static bool Has(nuint window, string property, string atom) => IsReady && Longs(window, property).Contains((nint)Atom(atom));

    internal static void SetAtoms(nuint window, string property, params string[] atoms)
    {
        if (!IsReady) return;
        lock (Lock)
        {
            nint[] values = [.. atoms.Select(a => (nint)Atom(a))];
            _ = XChangeProperty(Display, window, Atom(property), 4, 32, 0, values, values.Length);
            _ = XFlush(Display);
        }
    }

    internal static void SetNumbers(nuint window, string property, params nint[] values)
    {
        if (!IsReady) return;
        lock (Lock)
        {
            _ = XChangeProperty(Display, window, Atom(property), 6, 32, 0, values, values.Length);
            _ = XFlush(Display);
        }
    }

    internal static void SetWindow(nuint window, string property, nuint value)
    {
        if (!IsReady) return;
        lock (Lock)
        {
            _ = XChangeProperty(Display, window, Atom(property), 33, 32, 0, [(nint)value], 1);
            _ = XFlush(Display);
        }
    }

    internal static void Delete(nuint window, string property)
    {
        if (!IsReady) return;
        lock (Lock)
        {
            _ = XDeleteProperty(Display, window, Atom(property));
            _ = XFlush(Display);
        }
    }

    /// <summary>Permintaan ke pengelola jendela, sesuai standar EWMH.</summary>
    internal static void Ask(nuint window, string message, params nint[] data)
    {
        if (!IsReady) return;
        lock (Lock)
        {
            var e = new ClientMessage { Type = 33, Display = Display, Window = window, MessageType = Atom(message), Format = 32 };
            (e.A, e.B, e.C, e.D, e.E) = (data.ElementAtOrDefault(0), data.ElementAtOrDefault(1), data.ElementAtOrDefault(2), data.ElementAtOrDefault(3), data.ElementAtOrDefault(4));
            _ = XSendEvent(Display, Root, 0, (1 << 19) | (1 << 20), ref e);
            _ = XFlush(Display);
        }
    }

    internal static bool Attributes(nuint window, out WindowAttributes attributes)
    {
        attributes = default;
        if (!IsReady || window == 0) return false;
        lock (Lock) return XGetWindowAttributes(Display, window, out attributes) != 0;
    }

    /// <summary>Letak isi jendela di layar, tanpa bingkainya.</summary>
    internal static (int X, int Y) Origin(nuint window)
    {
        if (!IsReady) return default;
        lock (Lock) return XTranslateCoordinates(Display, window, Root, 0, 0, out int x, out int y, out _) != 0 ? (x, y) : default;
    }

    internal delegate int ErrorHandler(nint display, nint e);

    [StructLayout(LayoutKind.Sequential)]
    internal struct ClientMessage { public int Type; public nuint Serial; public int SendEvent; public nint Display; public nuint Window, MessageType; public int Format; public nint A, B, C, D, E; private unsafe fixed long _pad[16]; }

    [StructLayout(LayoutKind.Sequential)]
    internal struct WindowAttributes
    {
        public int X, Y, Width, Height, Border, Depth;
        public nint Visual;
        public nuint Root;
        public int Class, BitGravity, WinGravity, BackingStore;
        public nuint Planes, Pixel;
        public int SaveUnder;
        public nuint Colormap;
        public int MapInstalled, MapState;
        public nint AllEvents, YourEvents, DoNotPropagate;
        public int OverrideRedirect;
        public nint Screen;
    }

    [StructLayout(LayoutKind.Sequential)] internal struct WindowChanges { public int X, Y, Width, Height, Border; public nuint Sibling; public int Mode; }
    [StructLayout(LayoutKind.Sequential)] internal struct MonitorInfo { public nuint Name; public int Primary, Automatic, Outputs, X, Y, Width, Height, MillimetersWide, MillimetersTall; public nint List; }
    [StructLayout(LayoutKind.Sequential)] internal struct KeyboardState { public byte Group, LockedGroup; public ushort BaseGroup, LatchedGroup; public byte Mods, BaseMods, LatchedMods, LockedMods, Compat, Grab, CompatGrab, Lookup, CompatLookup; public ushort Pointer; }
    [StructLayout(LayoutKind.Sequential)] internal struct Idle { public nuint Window; public int State, Kind; public nuint Until, Since, Mask; }
    [StructLayout(LayoutKind.Sequential)]
    internal struct Image { public int Width, Height, Offset, Format; public nint Data; public int ByteOrder, Unit, BitOrder, Pad, Depth, Stride, BitsPerPixel; public nuint Red, Green, Blue; }

    private const string Lib = "libX11.so.6";
    [DllImport(Lib)] internal static extern int XInitThreads();
    [DllImport(Lib)] internal static extern nint XOpenDisplay([MarshalAs(UnmanagedType.LPUTF8Str)] string? name);
    [DllImport(Lib)] internal static extern int XCloseDisplay(nint display);
    [DllImport(Lib)] internal static extern nint XSetErrorHandler(ErrorHandler handler);
    [DllImport(Lib)] internal static extern nuint XDefaultRootWindow(nint display);
    [DllImport(Lib)] internal static extern nuint XInternAtom(nint display, [MarshalAs(UnmanagedType.LPUTF8Str)] string name, int onlyIfExists);
    [DllImport(Lib)] internal static extern int XGetWindowProperty(nint display, nuint window, nuint property, nint offset, nint length, int delete, nuint type, out nuint actual, out int format, out nuint count, out nuint left, out nint data);
    [DllImport(Lib)] internal static extern int XDeleteProperty(nint display, nuint window, nuint property);
    [DllImport(Lib)] internal static extern int XChangeProperty(nint display, nuint window, nuint property, nuint type, int format, int mode, nint[] data, int count);
    [DllImport(Lib)] internal static extern int XSendEvent(nint display, nuint window, int propagate, nint mask, ref ClientMessage e);
    [DllImport(Lib)] internal static extern int XFree(nint data);
    [DllImport(Lib)] internal static extern int XFlush(nint display);
    [DllImport(Lib)] internal static extern int XSync(nint display, int discard);
    [DllImport(Lib)] internal static extern int XMoveWindow(nint display, nuint window, int x, int y);
    [DllImport(Lib)] internal static extern int XMoveResizeWindow(nint display, nuint window, int x, int y, uint width, uint height);
    [DllImport(Lib)] internal static extern int XConfigureWindow(nint display, nuint window, uint mask, ref WindowChanges changes);
    [DllImport(Lib)] internal static extern int XRaiseWindow(nint display, nuint window);
    [DllImport(Lib)] internal static extern int XLowerWindow(nint display, nuint window);
    [DllImport(Lib)] internal static extern int XIconifyWindow(nint display, nuint window, int screen);
    [DllImport(Lib)] internal static extern int XDefaultScreen(nint display);
    [DllImport(Lib)] internal static extern int XSetInputFocus(nint display, nuint window, int revert, nuint time);
    [DllImport(Lib)] internal static extern int XGetWindowAttributes(nint display, nuint window, out WindowAttributes attributes);
    [DllImport(Lib)] internal static extern int XTranslateCoordinates(nint display, nuint from, nuint to, int x, int y, out int toX, out int toY, out nuint child);
    [DllImport(Lib)] internal static extern int XQueryPointer(nint display, nuint window, out nuint root, out nuint child, out int x, out int y, out int windowX, out int windowY, out uint mask);
    [DllImport(Lib)] internal static extern int XQueryTree(nint display, nuint window, out nuint root, out nuint parent, out nint children, out uint count);
    [DllImport(Lib)] internal static extern nint XGetImage(nint display, nuint drawable, int x, int y, uint width, uint height, nuint planes, int format);
    [DllImport(Lib)] internal static extern int XDestroyImage(nint image);
    [DllImport(Lib)] internal static extern int XFreePixmap(nint display, nuint pixmap);
    [DllImport(Lib)] internal static extern byte XKeysymToKeycode(nint display, nuint symbol);
    [DllImport(Lib)] internal static extern nuint XkbKeycodeToKeysym(nint display, byte code, int group, int level);
    [DllImport(Lib)] internal static extern int XGrabKey(nint display, int code, uint modifiers, nuint window, int owner, int pointer, int keyboard);
    [DllImport(Lib)] internal static extern int XUngrabKey(nint display, int code, uint modifiers, nuint window);
    [DllImport(Lib)] internal static extern int XSelectInput(nint display, nuint window, nint mask);
    [DllImport(Lib)] internal static extern unsafe int XNextEvent(nint display, void* e);
    [DllImport(Lib)] internal static extern int XPending(nint display);
    [DllImport(Lib)] internal static extern int XConnectionNumber(nint display);
    [DllImport(Lib)] internal static extern unsafe int XGetEventData(nint display, void* cookie);
    [DllImport(Lib)] internal static extern unsafe void XFreeEventData(nint display, void* cookie);
    [DllImport(Lib)] internal static extern int XQueryExtension(nint display, [MarshalAs(UnmanagedType.LPUTF8Str)] string name, out int major, out int firstEvent, out int firstError);
    [DllImport(Lib)] internal static extern int XkbGetState(nint display, uint device, out KeyboardState state);
    [DllImport(Lib)] internal static extern int XkbLockGroup(nint display, uint device, uint group);
    [DllImport(Lib)] internal static extern int XkbGetIndicatorState(nint display, uint device, out uint state);
    [DllImport(Lib)] internal static extern nuint XCreateSimpleWindow(nint display, nuint parent, int x, int y, uint width, uint height, uint border, nuint borderColor, nuint background);
    [DllImport("libXrandr.so.2")] internal static extern nint XRRGetMonitors(nint display, nuint window, int active, out int count);
    [DllImport("libXrandr.so.2")] internal static extern void XRRFreeMonitors(nint monitors);
    [DllImport("libXrandr.so.2")] internal static extern nint XRRGetScreenInfo(nint display, nuint window);
    [DllImport("libXrandr.so.2")] internal static extern short XRRConfigCurrentRate(nint config);
    [DllImport("libXrandr.so.2")] internal static extern void XRRFreeScreenConfigInfo(nint config);
    [DllImport("libXss.so.1")] internal static extern nint XScreenSaverAllocInfo();
    [DllImport("libXss.so.1")] internal static extern int XScreenSaverQueryInfo(nint display, nuint window, nint info);
    [DllImport("libXtst.so.6")] internal static extern int XTestFakeKeyEvent(nint display, uint code, int press, nuint delay);
    [DllImport("libXi.so.6")] internal static extern unsafe int XISelectEvents(nint display, nuint window, void* masks, int count);
    [DllImport("libXi.so.6")] internal static extern int XIQueryVersion(nint display, ref int major, ref int minor);
    [StructLayout(LayoutKind.Sequential)] internal struct Rectangle { internal short X, Y; internal ushort Width, Height; }
    [DllImport("libXfixes.so.3")] internal static extern int XFixesQueryExtension(nint display, out int events, out int errors);
    [DllImport("libXfixes.so.3")] internal static extern void XFixesSelectSelectionInput(nint display, nuint window, nuint selection, nuint mask);
    [DllImport("libXfixes.so.3")] internal static extern unsafe nuint XFixesCreateRegion(nint display, void* rectangles, int count);
    [DllImport("libXfixes.so.3")] internal static extern void XFixesSetWindowShapeRegion(nint display, nuint window, int kind, int x, int y, nuint region);
    [DllImport("libXfixes.so.3")] internal static extern void XFixesDestroyRegion(nint display, nuint region);
    [DllImport("libXcomposite.so.1")] internal static extern nuint XCompositeNameWindowPixmap(nint display, nuint window);
    [DllImport("libXcomposite.so.1")] internal static extern void XCompositeRedirectWindow(nint display, nuint window, int update);
}
