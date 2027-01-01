using System.Reflection;
using System.Windows;
using System.Windows.Media.Imaging;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using Lekuk.Core;

namespace Lekuk.App.Ui;

/// <summary>Meniru mouse dan membaca bagian tampilan, untuk pemeriksa tampilan.</summary>
internal static class Probe
{
    private static readonly Avalonia.Input.Pointer Finger = new(77, PointerType.Mouse, true);
    private static Visual RootOf(Visual on) => TopLevel.GetTopLevel(on) ?? on;
    private static PointerPointProperties Buttons(PointerUpdateKind kind) => new(kind == PointerUpdateKind.LeftButtonPressed ? RawInputModifiers.LeftMouseButton : RawInputModifiers.None, kind);

    public static void Hover(Avalonia.Controls.Control on) => on.RaiseEvent(new PointerEventArgs(InputElement.PointerEnteredEvent, on, Finger, RootOf(on), default, 0, Buttons(PointerUpdateKind.Other), KeyModifiers.None));
    public static void Wheel(Avalonia.Controls.Control on, int delta) => on.RaiseEvent(new PointerWheelEventArgs(on, Finger, RootOf(on), default, 0, Buttons(PointerUpdateKind.Other), KeyModifiers.None, new Vector(0, delta / 120.0)));
    public static void Click(Button on) => typeof(Button).GetMethod("OnClick", BindingFlags.Instance | BindingFlags.NonPublic, [])!.Invoke(on, null);

    public static bool Press(Avalonia.Controls.Control on)
    {
        // Hanya sampai ke elemennya: apakah jendelanya sudah mengambil tekanan ini lebih dulu.
        bool arrived = false;
        void Arrive(object? sender, PointerPressedEventArgs e) => arrived = !e.Handled;
        on.AddHandler(InputElement.PointerPressedEvent, Arrive, RoutingStrategies.Tunnel, true);
        on.RaiseEvent(new PointerPressedEventArgs(on, Finger, RootOf(on), default, 0, Buttons(PointerUpdateKind.LeftButtonPressed), KeyModifiers.None));
        on.RemoveHandler(InputElement.PointerPressedEvent, Arrive);
        Finger.Capture(null);
        return !arrived;
    }

    public static AvaloniaObject? Hit(Avalonia.Controls.Control root, Point at) => root.InputHitTest(at) as AvaloniaObject;
    public static Avalonia.Controls.Control Named(Avalonia.Controls.Control page, string name) => page.FindControl<Avalonia.Controls.Control>(name)!;
    public static Avalonia.Controls.Control Filled(Slider slider) => Native.Part(slider, "PART_DecreaseButton")!;
    public static Avalonia.Controls.Control Opener(ComboBox box) => Native.Part(box, "Back")!;
    public static RenderTargetBitmap Paper(double width, double height, double scale) => new(new PixelSize(Math.Max(1, (int)(width * scale)), Math.Max(1, (int)(height * scale))), new Vector(96 * scale, 96 * scale));
    /// <summary>Mengambil gambar jendela seperti yang benar-benar sampai ke layar; dipasang oleh pemotret tanpa layar.</summary>
    internal static Func<TopLevel, Bitmap?>? Frame { get; set; }

    // Avalonia mengosongkan bitmapnya setiap kali merender, jadi tiap lapisan digambar terpisah lalu ditumpuk.
    public static void Stack(RenderTargetBitmap to, params Visual[] layers)
    {
        var made = layers.Select(layer =>
        {
            if (layer is TopLevel window && Frame?.Invoke(window) is { } frame) return System.Windows.Media.Imaging.BitmapNames.Make(frame.PixelSize.Width, frame.PixelSize.Height, frame.Read(), frame.PixelSize.Width * 4, Avalonia.Platform.AlphaFormat.Premul);
            var one = new RenderTargetBitmap(to.PixelSize, to.Dpi);
            one.Render(layer);
            return (Bitmap)one;
        }).ToArray();
        using var paper = to.CreateDrawingContext();
        foreach (var one in made) paper.DrawImage(one, new Rect(one.Size));
    }

    public static void Crash(string message) => Dispatcher.UIThread.Post(() => throw new InvalidOperationException(message));

    public static (Func<string> Text, Action Press, Func<bool> IsShown) LyricsLock(SettingsService settings)
    {
        var (item, refresh, press) = TrayIcon.LyricsLock(settings);
        return (() => { refresh(); return item.Header ?? ""; }, press, () => { refresh(); return item.IsVisible; });
    }
}
