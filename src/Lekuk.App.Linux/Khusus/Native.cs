using System.Windows;
using System.Windows.Media.Animation;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Templates;
using Avalonia.Markup.Xaml;
using Avalonia.VisualTree;

namespace Lekuk.App.Ui;

/// <summary>Hal kecil yang caranya berbeda di WPF dan Avalonia. Isinya mengikuti Native.cs milik Windows.</summary>
public static class Native
{
    // WPF menandai semua induk begitu isinya berubah; Avalonia baru melakukannya saat menyusun, jadi ditandai di sini.
    public static void Measure(Avalonia.Layout.Layoutable element, Size room)
    {
        Stale(element);
        element.Measure(room);

        static bool Stale(Visual at)
        {
            bool stale = at is Avalonia.Layout.Layoutable { IsMeasureValid: false };
            foreach (var child in at.GetVisualChildren()) stale |= Stale(child);
            if (stale && at is Avalonia.Layout.Layoutable { IsMeasureValid: true } fresh) fresh.InvalidateMeasure();
            return stale;
        }
    }

    public static void Repaint(ImageBrush brush) { var image = brush.ImageSource; brush.ImageSource = null; brush.ImageSource = image; }
    public static bool SeesPasswords => false;
    public static bool Skips(string label) => Words.Skipped.Contains(label);
    public static bool? ReplacesPanel => Lekuk.Platform.TopPanel.IsGnome ? Lekuk.Platform.TopPanel.IsReady : null;
    public static string Curl => "/usr/bin/curl";

    public static RelativePoint Origin(double x, double y) => new(x, y, RelativeUnit.Relative);

    // Sudut WPF dihitung dari pojok kiri atas, satu satuan ke arah itu.
    public static LinearGradientBrush Line(Color from, Color to, double angle) => Line([new(from, 0), new(to, 1)], angle);
    public static LinearGradientBrush Line(GradientStop[] stops, double angle) => Line(stops, default, new Point(Math.Cos(angle * Math.PI / 180), Math.Sin(angle * Math.PI / 180)));
    public static LinearGradientBrush Line(GradientStop[] stops, Point from, Point to, bool absolute = false, Transform? move = null)
    {
        var unit = absolute ? RelativeUnit.Absolute : RelativeUnit.Relative;
        var brush = new LinearGradientBrush { StartPoint = new(from, unit), EndPoint = new(to, unit) };
        brush.GradientStops.AddRange(stops);
        if (move is not null) brush.Transform = move;
        return brush;
    }

    public static RadialGradientBrush Glow(GradientStop[] stops) => Glow(stops, new Point(0.5, 0.5));
    public static RadialGradientBrush Glow(GradientStop[] stops, Point origin)
    {
        var brush = new RadialGradientBrush { GradientOrigin = new(origin, RelativeUnit.Relative) };
        brush.GradientStops.AddRange(stops);
        return brush;
    }
    public static RadialGradientBrush Glow(Color from, Color to, Point center, double radiusX, double radiusY)
    {
        var brush = Glow([new(from, 0), new(to, 1)], center);
        (brush.Center, brush.RadiusX, brush.RadiusY) = (new(center, RelativeUnit.Relative), new(radiusX, RelativeUnit.Relative), new(radiusY, RelativeUnit.Relative));
        return brush;
    }

    public static ResourceDictionary Dictionary(string path) => (ResourceDictionary)AvaloniaXamlLoader.Load(new Uri("avares://kcgnotch/" + System.IO.Path.ChangeExtension(path, ".axaml")));

    public static Rect AreaIn(Avalonia.Controls.Control element, Visual owner) => new Rect(element.Bounds.Size).TransformToAABB(element.TransformToVisual(owner) ?? Matrix.Identity);
    public static Point CornerIn(Avalonia.Controls.Control element, Visual other) => element.TranslatePoint(default, other) ?? default;
    public static Point ToScreen(Visual element, Point at)
    {
        if (TopLevel.GetTopLevel(element) is null) return at; // pemeriksa tampilan menggambar tanpa jendela
        var point = element.PointToScreen(at);
        return new(point.X, point.Y);
    }

    public static void Zoom(Avalonia.Controls.Control element, double scale)
    {
        if (element is System.Windows.Controls.IZoomed zoomed) zoomed.Zoom = scale;
        else throw new NotSupportedException(element.GetType().Name + " tidak bisa dibesarkan.");
    }

    public static void Fold(Avalonia.Controls.Control element, double from, double to, double milliseconds, IEasingFunction ease, Action? done = null)
    {
        double full = element.Bounds.Height;
        if (full <= 0) { element.Measure(Size.Infinity); full = Math.Max(0, element.DesiredSize.Height - element.Margin.Top - element.Margin.Bottom); }
        element.ClipToBounds = true;
        element.Play(Layoutable.HeightProperty, full * to, milliseconds, ease, full * from, () =>
        {
            if (to == 1) { element.BeginAnimation(Layoutable.HeightProperty, null); element.ClearValue(Layoutable.HeightProperty); element.ClipToBounds = false; }
            done?.Invoke();
        });
    }

    public static void Bare(Button button) => button.Template = new FuncControlTemplate<Button>((b, _) => new ContentPresenter { Name = "PART_ContentPresenter", Background = Brushes.Transparent, [!ContentPresenter.ContentProperty] = b[!ContentControl.ContentProperty] });

    public static Avalonia.Controls.Control? Part(TemplatedControl control, string name) => control.GetVisualDescendants().OfType<Avalonia.Controls.Control>().FirstOrDefault(c => c.Name == name);

    public static void Lines(ListBox list, Func<object?, Avalonia.Controls.Control?> create)
    {
        ScrollViewer.SetHorizontalScrollBarVisibility(list, ScrollBarVisibility.Disabled);
        list.ItemTemplate = new FuncDataTemplate<object?>((line, _) => create(line), false);
        list.Template = new FuncControlTemplate<ListBox>((box, names) => new ScrollViewer
        {
            Name = "PART_ScrollViewer", Focusable = false, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            Content = new ItemsPresenter { Name = "PART_ItemsPresenter", ItemsPanel = box.ItemsPanel }.RegisterInNameScope(names),
        }.RegisterInNameScope(names));
        // Barisnya sendiri bukan pilihan; yang bisa dipilih hanya tombol di dalamnya.
        list.ItemContainerTheme = new Avalonia.Styling.ControlTheme(typeof(ListBoxItem))
        {
            Setters =
            {
                new Avalonia.Styling.Setter(Avalonia.Input.InputElement.FocusableProperty, false),
                new Avalonia.Styling.Setter(TemplatedControl.TemplateProperty, new FuncControlTemplate<ListBoxItem>((item, _) => new ContentPresenter
                {
                    Name = "PART_ContentPresenter", [!ContentPresenter.ContentProperty] = item[!ContentControl.ContentProperty], [!ContentPresenter.ContentTemplateProperty] = item[!ContentControl.ContentTemplateProperty],
                })),
            },
        };
    }
}
