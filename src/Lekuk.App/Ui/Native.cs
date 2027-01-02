using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Lekuk.App.Ui;

/// <summary>Hal kecil yang caranya berbeda di WPF dan Avalonia. Versi Linux punya isinya sendiri dengan nama yang sama.</summary>
public static class Native
{
    /// <summary>Menghitung ukuran elemen sekarang juga, termasuk perubahan isinya yang belum sempat disusun ulang.</summary>
    public static void Measure(UIElement element, Size room) => element.Measure(room);

    /// <summary>Pengaturan yang tidak ada artinya di sistem ini, menurut teks Indonesianya.</summary>
    public static bool Skips(string label) => false;

    /// <summary>Bar atas bisa menggantikan panel milik desktop, dan apakah perantaranya siap. Null bila desktopnya tidak punya panel seperti itu.</summary>
    public static bool? ReplacesPanel => null;

    /// <summary>Program curl bawaan sistem.</summary>
    public static string Curl => System.IO.Path.Combine(Environment.SystemDirectory, "curl.exe");

    /// <summary>Isi gambarnya baru saja ditulis ulang. WPF mengetahuinya sendiri.</summary>
    public static void Repaint(ImageBrush brush) { }

    /// <summary>Kolom sandi di aplikasi lain bisa dikenali.</summary>
    public static bool SeesPasswords => true;

    /// <summary>Titik tumpu transformasi, 0 sampai 1 dari ukuran elemennya.</summary>
    public static Point Origin(double x, double y) => new(x, y);

    public static LinearGradientBrush Line(Color from, Color to, double angle) => new(from, to, angle);
    public static LinearGradientBrush Line(GradientStop[] stops, double angle) => new([.. stops], angle);
    /// <param name="absolute">Titiknya dalam satuan layar, bukan bagian dari ukuran elemennya.</param>
    public static LinearGradientBrush Line(GradientStop[] stops, Point from, Point to, bool absolute = false, Transform? move = null)
    {
        var brush = new LinearGradientBrush([.. stops], from, to);
        if (absolute) brush.MappingMode = BrushMappingMode.Absolute;
        if (move is not null) brush.Transform = move;
        return brush;
    }

    public static RadialGradientBrush Glow(GradientStop[] stops) => new([.. stops]);
    public static RadialGradientBrush Glow(GradientStop[] stops, Point origin) => new([.. stops]) { GradientOrigin = origin };
    public static RadialGradientBrush Glow(Color from, Color to, Point center, double radiusX, double radiusY) => new(from, to) { Center = center, GradientOrigin = center, RadiusX = radiusX, RadiusY = radiusY };

    /// <summary>Kumpulan gaya dari berkas XAML di proyek ini.</summary>
    public static ResourceDictionary Dictionary(string path) => new() { Source = new Uri("/KcgNotch;component/" + path, UriKind.Relative) };

    /// <summary>Letak elemen ini di dalam induknya.</summary>
    public static Rect AreaIn(FrameworkElement element, Visual owner) => element.TransformToAncestor(owner).TransformBounds(new Rect(0, 0, element.ActualWidth, element.ActualHeight));
    public static Point CornerIn(UIElement element, UIElement other) => element.TranslatePoint(default, other);
    /// <summary>Titik di dalam elemen ini, dihitung dalam piksel layar.</summary>
    public static Point ToScreen(Visual element, Point at) => element.PointToScreen(at);

    /// <summary>Membesarkan elemen beserta tempat yang dipakainya.</summary>
    public static void Zoom(FrameworkElement element, double scale)
    {
        if (element.LayoutTransform is not ScaleTransform old || old.ScaleX != scale || old.ScaleY != scale) element.LayoutTransform = new ScaleTransform(scale, scale);
    }

    /// <summary>Elemennya terlipat atau terbuka ke bawah, dan tetangganya ikut bergeser.</summary>
    /// <param name="done">Selesai membuka.</param>
    public static void Fold(FrameworkElement element, double from, double to, double milliseconds, System.Windows.Media.Animation.IEasingFunction ease, Action? done = null)
    {
        var fold = new ScaleTransform(1, 1);
        element.LayoutTransform = fold;
        fold.Play(ScaleTransform.ScaleYProperty, to, milliseconds, ease, from, () =>
        {
            if (to == 1 && element.LayoutTransform == fold) element.LayoutTransform = Transform.Identity;
            done?.Invoke();
        });
    }

    /// <summary>Tombol yang hanya terdiri dari isinya.</summary>
    public static void Bare(Button button) => button.Template = new ControlTemplate(typeof(Button)) { VisualTree = new FrameworkElementFactory(typeof(ContentPresenter)) };

    /// <summary>Bagian bernama di dalam templat kontrol ini.</summary>
    public static FrameworkElement? Part(Control control, string name) => control.Template.FindName(name, control) as FrameworkElement;

    /// <summary>Daftar panjang yang barisnya baru dibuat saat terlihat. Barisnya sendiri bukan pilihan.</summary>
    public static void Lines(ListBox list, Func<object?, FrameworkElement?> create)
    {
        VirtualizingPanel.SetIsVirtualizing(list, true);
        VirtualizingPanel.SetVirtualizationMode(list, VirtualizationMode.Recycling);
        VirtualizingPanel.SetScrollUnit(list, ScrollUnit.Pixel);
        ScrollViewer.SetCanContentScroll(list, true);
        ScrollViewer.SetHorizontalScrollBarVisibility(list, ScrollBarVisibility.Disabled);
        list.ItemsPanel = new ItemsPanelTemplate(new FrameworkElementFactory(typeof(VirtualizingStackPanel)));
        var host = new FrameworkElementFactory(typeof(LineHost));
        host.SetValue(LineHost.CreateProperty, create);
        list.ItemTemplate = new DataTemplate { VisualTree = host };
        var plain = new Style(typeof(ListBoxItem));
        plain.Setters.Add(new Setter(UIElement.FocusableProperty, false));
        plain.Setters.Add(new Setter(Control.TemplateProperty, new ControlTemplate(typeof(ListBoxItem)) { VisualTree = new FrameworkElementFactory(typeof(ContentPresenter)) }));
        list.ItemContainerStyle = plain;
        var frame = new FrameworkElementFactory(typeof(ScrollViewer));
        frame.SetValue(UIElement.FocusableProperty, false);
        frame.SetValue(ScrollViewer.CanContentScrollProperty, true);
        frame.SetValue(ScrollViewer.VerticalScrollBarVisibilityProperty, ScrollBarVisibility.Auto);
        frame.SetValue(ScrollViewer.HorizontalScrollBarVisibilityProperty, ScrollBarVisibility.Disabled);
        frame.AppendChild(new FrameworkElementFactory(typeof(ItemsPresenter)));
        list.Template = new ControlTemplate(typeof(ListBox)) { VisualTree = frame };
    }

    private sealed class LineHost : Decorator
    {
        internal static readonly DependencyProperty CreateProperty = DependencyProperty.Register("Create", typeof(Func<object?, FrameworkElement?>), typeof(LineHost), new PropertyMetadata(null, (d, _) => ((LineHost)d).Fill()));
        public LineHost() => DataContextChanged += (_, _) => Fill();
        private void Fill() => Child = ((Func<object?, FrameworkElement?>?)GetValue(CreateProperty))?.Invoke(DataContext);
    }
}
