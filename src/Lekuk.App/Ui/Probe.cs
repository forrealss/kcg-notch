using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Lekuk.Core;

namespace Lekuk.App.Ui;

/// <summary>Meniru mouse dan membaca bagian tampilan, untuk pemeriksa tampilan. Versi Linux punya isinya sendiri dengan nama yang sama.</summary>
internal static class Probe
{
    public static void Hover(UIElement on) => on.RaiseEvent(new MouseEventArgs(Mouse.PrimaryDevice, 0) { RoutedEvent = Mouse.MouseEnterEvent });
    public static void Wheel(UIElement on, int delta) => on.RaiseEvent(new MouseWheelEventArgs(Mouse.PrimaryDevice, 0, delta) { RoutedEvent = Mouse.PreviewMouseWheelEvent });
    public static void Click(ButtonBase on) => typeof(ButtonBase).GetMethod("OnClick", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!.Invoke(on, null);

    /// <returns>Tekanannya sudah diurus sebelum sampai ke elemen ini.</returns>
    public static bool Press(UIElement on)
    {
        var press = new MouseButtonEventArgs(Mouse.PrimaryDevice, 0, MouseButton.Left) { RoutedEvent = Mouse.PreviewMouseDownEvent };
        on.RaiseEvent(press);
        return press.Handled;
    }

    public static DependencyObject? Hit(UIElement root, Point at) => root.InputHitTest(at) as DependencyObject;
    public static FrameworkElement Named(FrameworkElement page, string name) => (FrameworkElement)page.FindName(name);
    public static FrameworkElement Filled(Slider slider) => ((Track)slider.Template.FindName("PART_Track", slider)).DecreaseRepeatButton;
    /// <summary>Bidang pilihan yang menerima klik.</summary>
    public static FrameworkElement Opener(ComboBox box) => (FrameworkElement)box.Template.FindName("Opener", box);
    public static RenderTargetBitmap Paper(double width, double height, double scale) => new((int)(width * scale), (int)(height * scale), 96 * scale, 96 * scale, PixelFormats.Pbgra32);

    public static void Stack(RenderTargetBitmap to, params Visual[] layers) { foreach (var layer in layers) to.Render(layer); }

    /// <summary>Galat yang tidak ditangkap siapa pun.</summary>
    public static void Crash(string message) => _ = Application.Current.Dispatcher.BeginInvoke((Action)(() => throw new InvalidOperationException(message)));

    /// <summary>Pilihan membuka kunci lirik di menu ikon: tulisannya, menekannya, dan apakah pilihannya tampil.</summary>
    public static (Func<string> Text, Action Press, Func<bool> IsShown) LyricsLock(SettingsService settings)
    {
        var menu = new ProbeMenu();
        var item = TrayIcon.AddLyricsLock(menu, settings);
        return (() => { menu.Probe(); return item.Text ?? ""; }, item.PerformClick, () => { menu.Probe(); return item.Available; });
    }
}
