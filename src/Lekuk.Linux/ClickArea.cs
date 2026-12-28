using System.Runtime.InteropServices;

namespace Lekuk.Linux;

/// <summary>
/// Membatasi bagian jendela yang menerima mouse. Di X11, bagian yang transparan tetap menangkap klik,
/// jadi tanpa ini area kosong di sekitar notch akan menghalangi jendela di bawahnya.
/// </summary>
public sealed class ClickArea : IDisposable
{
    private const int ShapeBounding = 0, ShapeInput = 2;
    private readonly nuint _window;
    private nint _display;
    private (int, int, int, int, bool) _applied;
    private bool _cut;

    private ClickArea(nint display, nuint window) => (_display, _window) = (display, window);

    /// <returns>Null bila bukan X11 atau pustakanya tidak ada; jendelanya harus diperkecil sendiri.</returns>
    public static ClickArea? For(nint window)
    {
        if (!OperatingSystem.IsLinux()) return null;
        try
        {
            nint display = XOpenDisplay(null);
            if (display == 0) return null;
            if (XFixesQueryExtension(display, out _, out _) != 0) return new(display, (nuint)window);
            _ = XCloseDisplay(display);
            return null;
        }
        catch (Exception ex) when (ex is DllNotFoundException or EntryPointNotFoundException) { return null; }
    }

    /// <summary>Dalam piksel, dihitung dari sudut kiri atas jendela.</summary>
    /// <param name="cut">Jendelanya ikut dipotong. Tanpa compositor tidak ada tembus pandang, jadi area kosongnya akan tampil sebagai kotak hitam.</param>
    public void Set(int x, int y, int width, int height, bool cut = false)
    {
        if (_display == 0 || _applied == (x, y, width, height, cut)) return;
        _applied = (x, y, width, height, cut);
        var area = new XRectangle { X = (short)x, Y = (short)y, Width = (ushort)width, Height = (ushort)height };
        nuint region = XFixesCreateRegion(_display, in area, 1);
        XFixesSetWindowShapeRegion(_display, _window, ShapeInput, 0, 0, region);
        if (cut || _cut) XFixesSetWindowShapeRegion(_display, _window, ShapeBounding, 0, 0, cut ? region : 0); // 0 mengembalikan bentuk utuhnya
        _cut = cut;
        XFixesDestroyRegion(_display, region);
        _ = XFlush(_display);
    }

    public void Dispose()
    {
        if (_display != 0) _ = XCloseDisplay(_display);
        _display = 0;
    }

    [StructLayout(LayoutKind.Sequential)] private struct XRectangle { public short X, Y; public ushort Width, Height; }
    [DllImport("libX11.so.6")] private static extern nint XOpenDisplay([MarshalAs(UnmanagedType.LPUTF8Str)] string? name);
    [DllImport("libX11.so.6")] private static extern int XCloseDisplay(nint display);
    [DllImport("libX11.so.6")] private static extern int XFlush(nint display);
    [DllImport("libXfixes.so.3")] private static extern int XFixesQueryExtension(nint display, out int events, out int errors);
    [DllImport("libXfixes.so.3")] private static extern nuint XFixesCreateRegion(nint display, in XRectangle rectangles, int count);
    [DllImport("libXfixes.so.3")] private static extern void XFixesSetWindowShapeRegion(nint display, nuint window, int kind, int x, int y, nuint region);
    [DllImport("libXfixes.so.3")] private static extern void XFixesDestroyRegion(nint display, nuint region);
}
