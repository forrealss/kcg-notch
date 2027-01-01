using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;
using Tmds.DBus.Protocol;

namespace Lekuk.Platform;

public static class ScreenCapture
{
    public static ScreenImage? Grab()
    {
        if (Desktop.IsWayland && FromPortal() is { } granted) return granted;
        if (!X11.Attributes(X11.Root, out var root)) return null;
        return Take(X11.Root, root.Width, root.Height) is { } pixels ? new(new(0, 0, root.Width, root.Height), pixels) : null;
    }

    /// <summary>Isi jendela atau layar sebagai BGRX.</summary>
    internal static byte[]? Take(nuint drawable, int width, int height)
    {
        if (!X11.IsReady || width <= 0 || height <= 0) return null;
        lock (X11.Lock)
        {
            nint image = X11.XGetImage(X11.Display, drawable, 0, 0, (uint)width, (uint)height, nuint.MaxValue, 2);
            if (image == 0) return null;
            try
            {
                var info = Marshal.PtrToStructure<X11.Image>(image);
                if (info.BitsPerPixel != 32) return null;
                var pixels = new byte[width * height * 4];
                for (int y = 0; y < height; y++) Marshal.Copy(info.Data + y * info.Stride, pixels, y * width * 4, width * 4);
                if (info.Red == 0xFF) for (int i = 0; i < pixels.Length; i += 4) (pixels[i], pixels[i + 2]) = (pixels[i + 2], pixels[i]);
                for (int i = 3; i < pixels.Length; i += 4) pixels[i] = 255;
                return pixels;
            }
            finally { _ = X11.XDestroyImage(image); }
        }
    }

    /// <summary>Di Wayland hanya portal desktop yang boleh memotret layar; desktopnya bisa meminta izin pengguna lebih dulu.</summary>
    private static ScreenImage? FromPortal() => Task.Run(PortalAsync).GetAwaiter().GetResult();

    private static async Task<ScreenImage?> PortalAsync()
    {
        const string service = "org.freedesktop.portal.Desktop";
        if (await Bus.SessionAsync() is not { } bus) return null;
        string token = "kcgnotch" + Environment.TickCount64.ToString(CultureInfo.InvariantCulture), path = $"/org/freedesktop/portal/desktop/request/{(bus.UniqueName ?? "").TrimStart(':').Replace('.', '_')}/{token}";
        var done = new TaskCompletionSource<string?>(TaskCreationOptions.RunContinuationsAsynchronously);
        try
        {
            using var watch = await bus.AddMatchAsync(new MatchRule { Type = MessageType.Signal, Path = path, Interface = "org.freedesktop.portal.Request", Member = "Response" }, static (m, _) =>
            {
                var r = m.GetBodyReader();
                return r.ReadUInt32() == 0 && r.ReadDictionaryOfStringToVariantValue().TryGetValue("uri", out var uri) ? uri.GetString() : null;
            }, (Notification<string?> n) => done.TrySetResult(n.IsCompletion ? null : n.Value), false, ObserverFlags.EmitOnConnectionClosed);
            if (!await Bus.SendAsync(bus, service, "/org/freedesktop/portal/desktop", "org.freedesktop.portal.Screenshot", "Screenshot", "sa{sv}", (ref w) =>
            {
                w.WriteString("");
                w.WriteDictionary(new Dictionary<string, VariantValue> { ["handle_token"] = token, ["interactive"] = false });
            })) return null;
            if (await Task.WhenAny(done.Task, Task.Delay(30_000)) != done.Task || done.Task.Result is not { } found || !Uri.TryCreate(found, UriKind.Absolute, out var file)) return null;
            var picture = ShellIcons.Decode(file.LocalPath, 0);
            File.Delete(file.LocalPath); // portal menaruhnya di folder gambar pengguna; KCG Notch menyimpan hasil pilihannya sendiri
            return picture is null ? null : new(new(0, 0, picture.Width, picture.Height), picture.Data);
        }
        catch (Exception ex) when (Bus.IsGone(ex) || ex is UnauthorizedAccessException) { return null; }
    }

    /// <summary>X11 tidak bisa mengecualikan jendela dari tangkapan, jadi jendelanya dibuat tembus pandang sebentar.</summary>
    public static bool SetHidden(nint hwnd, bool hidden)
    {
        if (hwnd <= 0 || !X11.IsReady) return false;
        X11.SetNumbers((nuint)hwnd, "_NET_WM_WINDOW_OPACITY", hidden ? 0 : unchecked((nint)0xFFFFFFFF));
        return true;
    }

    public static IReadOnlyList<ScreenRect> Windows() => [.. AppWindows.Front().Where(w => AppWindows.IsShown(w) && AppWindows.IsTaskbarWindow(w)).Select(AppWindows.Bounds)];

    public static void Cover(nint hwnd, ScreenRect r)
    {
        if (hwnd <= 0 || !X11.IsReady) return;
        lock (X11.Lock) { _ = X11.XMoveResizeWindow(X11.Display, (nuint)hwnd, r.Left, r.Top, (uint)r.Width, (uint)r.Height); _ = X11.XRaiseWindow(X11.Display, (nuint)hwnd); _ = X11.XFlush(X11.Display); }
    }
}

public static class WindowPicture
{
    /// <summary>Isi jendela lain, juga yang tertutup. Hanya jendela X11; jendela Wayland tidak bisa dibaca aplikasi lain.</summary>
    public static IconPixels? Read(nint hwnd, int most)
    {
        if (hwnd <= 0 || !X11.Attributes((nuint)hwnd, out var a) || a.MapState != 2) return null;
        try
        {
            nuint pixmap;
            lock (X11.Lock)
            {
                X11.XCompositeRedirectWindow(X11.Display, (nuint)hwnd, 0);
                _ = X11.XSync(X11.Display, 0);
                pixmap = X11.XCompositeNameWindowPixmap(X11.Display, (nuint)hwnd);
            }
            var pixels = ScreenCapture.Take(pixmap != 0 ? pixmap : (nuint)hwnd, a.Width, a.Height);
            if (pixmap != 0) lock (X11.Lock) _ = X11.XFreePixmap(X11.Display, pixmap);
            if (pixels is null) return null;
            int step = Math.Max(1, (int)Math.Ceiling(Math.Max(a.Width, a.Height) / (double)most));
            if (step == 1) return new(a.Width, a.Height, pixels);
            // Rata-rata tiap kotak, supaya tulisannya tetap halus saat dikecilkan.
            int w = a.Width / step, h = a.Height / step;
            var small = new byte[w * h * 4];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                    for (int c = 0; c < 4; c++)
                    {
                        int sum = 0;
                        for (int dy = 0; dy < step; dy++) for (int dx = 0; dx < step; dx++) sum += pixels[((y * step + dy) * a.Width + x * step + dx) * 4 + c];
                        small[(y * w + x) * 4 + c] = (byte)(sum / (step * step));
                    }
            return new(w, h, small);
        }
        catch (Exception ex) when (ex is DllNotFoundException or EntryPointNotFoundException) { return null; }
    }
}

/// <summary>Membaca tulisan di gambar dengan Tesseract, bila terpasang.</summary>
public static class ScreenText
{
    public static int LongestSide => 6000;
    public static bool IsMissing => !Tools.Has("tesseract");

    public static Task<string> ReadAsync(byte[] pixels, int width, int height) => Task.Run(() =>
    {
        byte[] head = Encoding.ASCII.GetBytes($"P6\n{width} {height}\n255\n"), image = new byte[head.Length + width * height * 3];
        head.CopyTo(image, 0);
        for (int i = 0, o = head.Length; i < width * height * 4; i += 4) (image[o++], image[o++], image[o++]) = (pixels[i + 2], pixels[i + 1], pixels[i]);
        string[] have = (Tools.Read("tesseract", "--list-langs") ?? "").Split('\n', StringSplitOptions.TrimEntries), want = [Code(CultureInfo.CurrentUICulture.TwoLetterISOLanguageName), "eng"];
        string languages = string.Join('+', want.Distinct().Where(have.Contains));
        return Tools.ReadBytes("tesseract", image, 30_000, languages.Length > 0 ? ["stdin", "stdout", "-l", languages] : ["stdin", "stdout"]) is { } text ? Encoding.UTF8.GetString(text) : "";
    });

    private static string Code(string language) => language switch { "id" => "ind", "ms" => "msa", "ar" => "ara", "ru" => "rus", "es" => "spa", "pt" => "por", "tr" => "tur", "pl" => "pol", _ => "eng" };
}

/// <summary>Suara dari eSpeak NG, bila terpasang.</summary>
public static class Speech
{
    private static string? Program => Tools.Has("espeak-ng") ? "espeak-ng" : Tools.Has("espeak") ? "espeak" : null;
    public static bool Has(string language) => Program is not null;
    public static Task<byte[]> SayAsync(string text, string language, double volume = 1) => Task.Run(() =>
        Program is { } program ? Tools.ReadBytes(program, null, 15_000, "--stdout", "-v", language, "-a", Math.Round(Math.Clamp(volume, 0, 1) * 100).ToString(CultureInfo.InvariantCulture), "--", text) ?? [] : []);
}

/// <summary>Halaman PDF sebagai gambar, lewat Poppler.</summary>
public sealed class PdfPages
{
    private readonly string _path;
    private readonly double[] _ratios;

    private PdfPages(string path, double[] ratios) => (_path, _ratios) = (path, ratios);
    public int Count => _ratios.Length;

    public static Task<PdfPages> OpenAsync(string path) => Task.Run(() =>
    {
        string text = Tools.Read("pdfinfo", "-f", "1", "-l", "2000", "--", path) ?? throw new IOException("pdfinfo");
        var ratios = System.Text.RegularExpressions.Regex.Matches(text, @"^Page\s+\d+ size:\s*([\d.]+) x ([\d.]+)", System.Text.RegularExpressions.RegexOptions.Multiline)
            .Select(m => double.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture) / double.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture)).ToArray();
        return ratios.Length > 0 ? new PdfPages(path, ratios) : throw new IOException("pdf");
    });

    public double Ratio(int index) => _ratios[index];
    public Task<byte[]> RenderAsync(int index, int width) => Task.Run(() =>
    {
        string page = (index + 1).ToString(CultureInfo.InvariantCulture);
        return Tools.ReadBytes("pdftoppm", null, 20_000, "-png", "-f", page, "-l", page, "-scale-to-x", width.ToString(CultureInfo.InvariantCulture), "-scale-to-y", "-1", _path) ?? throw new IOException("pdftoppm");
    });
}

/// <summary>Kamera lewat V4L2, dalam bentuk YUYV yang disediakan semua webcam USB.</summary>
public sealed class CameraReader(Action<CameraFrame> arrived)
{
    private const int Width = 640, Height = 480;
    private readonly SemaphoreSlim _gate = new(1);
    private volatile bool _stop;
    private Task _loop = Task.CompletedTask;

    public async Task<CameraState> StartAsync()
    {
        await _gate.WaitAsync();
        try
        {
            _stop = true;
            await _loop;
            _stop = false;
            if (!OperatingSystem.IsLinux()) return CameraState.NoCamera;
            var state = CameraState.NoCamera;
            foreach (string device in Directory.EnumerateFiles("/dev", "video*").Order(StringComparer.Ordinal))
            {
                int file = open(device, 2);
                if (file < 0) { state = Marshal.GetLastPInvokeError() switch { 13 => CameraState.Denied, 16 => CameraState.Busy, _ => state }; continue; }
                if (Prepare(file) is { } buffers) { _loop = Task.Run(() => Loop(file, buffers)); return CameraState.Running; }
                if (Marshal.GetLastPInvokeError() == 16) state = CameraState.Busy;
                _ = close(file);
            }
            return state;
        }
        finally { _gate.Release(); }
    }

    public async Task StopAsync() { _stop = true; await _loop; }

    private const uint SetFormat = 0xC0D05605, Request = 0xC0145608, Query = 0xC0585609, Queue = 0xC058560F, Dequeue = 0xC0585611, On = 0x40045612, Off = 0x40045613;

    private static unsafe (nint At, nuint Size)[]? Prepare(int file)
    {
        byte* format = stackalloc byte[208];
        new Span<byte>(format, 208).Clear();
        *(int*)format = 1;
        (((uint*)(format + 8))[0], ((uint*)(format + 8))[1], ((uint*)(format + 8))[2], ((uint*)(format + 8))[3]) = (Width, Height, 0x56595559, 1);
        if (ioctl(file, SetFormat, format) != 0 || ((uint*)(format + 8))[0] != Width || ((uint*)(format + 8))[1] != Height || ((uint*)(format + 8))[2] != 0x56595559) return null;
        uint* request = stackalloc uint[5] { 4, 1, 1, 0, 0 };
        if (ioctl(file, Request, request) != 0 || request[0] < 2) return null;
        var buffers = new (nint, nuint)[request[0]];
        byte* b = stackalloc byte[88];
        for (uint i = 0; i < buffers.Length; i++)
        {
            Fill(b, i);
            if (ioctl(file, Query, b) != 0) return null;
            nuint size = *(uint*)(b + 72);
            nint at = mmap(0, size, 3, 1, file, (nint)(*(uint*)(b + 64)));
            if (at == -1) return null;
            buffers[i] = (at, size);
            if (ioctl(file, Queue, b) != 0) return null;
        }
        int kind = 1;
        return ioctl(file, On, &kind) == 0 ? buffers : null;
    }

    private static unsafe void Fill(byte* b, uint index)
    {
        new Span<byte>(b, 88).Clear();
        (((uint*)b)[0], ((uint*)b)[1], *(uint*)(b + 60)) = (index, 1, 1);
    }

    private unsafe void Loop(int file, (nint At, nuint Size)[] buffers)
    {
        byte* b = stackalloc byte[88];
        long* poll = stackalloc long[1];
        while (!_stop)
        {
            ((int*)poll)[0] = file;
            ((short*)poll)[2] = 1;
            if (CameraReader.poll(poll, 1, 200) <= 0) continue;
            Fill(b, 0);
            if (ioctl(file, Dequeue, b) != 0) break;
            var pixels = Convert(new ReadOnlySpan<byte>((void*)buffers[*(uint*)b].At, Math.Min(Width * Height * 2, (int)buffers[*(uint*)b].Size)), Width, Height);
            _ = ioctl(file, Queue, b);
            arrived(new(Width, Height, pixels));
        }
        int kind = 1;
        _ = ioctl(file, Off, &kind);
        foreach (var (at, size) in buffers) _ = munmap(at, size);
        _ = close(file);
    }

    internal static byte[] Convert(ReadOnlySpan<byte> yuyv, int width, int height)
    {
        var pixels = new byte[width * height * 4];
        for (int i = 0, o = 0; i + 3 < yuyv.Length && o + 7 < pixels.Length; i += 4, o += 8)
        {
            int u = yuyv[i + 1] - 128, v = yuyv[i + 3] - 128;
            Put(pixels, o, yuyv[i], u, v);
            Put(pixels, o + 4, yuyv[i + 2], u, v);
        }
        return pixels;

        static void Put(byte[] p, int o, int y, int u, int v)
        {
            int c = 298 * (y - 16) + 128;
            (p[o], p[o + 1], p[o + 2], p[o + 3]) = ((byte)Math.Clamp((c + 516 * u) >> 8, 0, 255), (byte)Math.Clamp((c - 100 * u - 208 * v) >> 8, 0, 255), (byte)Math.Clamp((c + 409 * v) >> 8, 0, 255), 255);
        }
    }

    [DllImport("libc", SetLastError = true)] private static extern int open([MarshalAs(UnmanagedType.LPUTF8Str)] string path, int flags);
    [DllImport("libc")] private static extern int close(int file);
    [DllImport("libc", SetLastError = true)] private static extern unsafe int ioctl(int file, nuint request, void* data);
    [DllImport("libc")] private static extern nint mmap(nint at, nuint size, int protection, int flags, int file, nint offset);
    [DllImport("libc")] private static extern int munmap(nint at, nuint size);
    [DllImport("libc")] private static extern unsafe int poll(void* files, nuint count, int milliseconds);
}
