using System.Windows;
using Avalonia.Controls.Presenters;
using Avalonia.VisualTree;
using Lekuk.App.Ui;
using Lekuk.Platform;

namespace Lekuk.App;

/// <summary>
/// Meneruskan klik di bagian jendela yang tidak digambari ke jendela di bawahnya. Windows melakukannya sendiri untuk piksel yang tembus pandang;
/// di X11 jendelanya menangkap klik di seluruh kotaknya, jadi bagian yang tergambar harus disebutkan.
/// </summary>
internal static class ClickArea
{
    private static readonly TimeSpan Pause = TimeSpan.FromMilliseconds(40);
    private static readonly Dictionary<Window, (PixelRect[] Parts, bool Cut)> Known = [];
    private static bool _watching, _waiting;

    internal static void Watch(Window window)
    {
        if (!Known.TryAdd(window, ([], false))) return;
        window.Closed += (_, _) => Known.Remove(window);
        window.Opened += (_, _) => Later();
        if (_watching) return;
        _watching = true;
        // Semua yang bisa menggeser, menampilkan, atau menyembunyikan gambar. Yang digambar ulang sendiri melapor lewat DrawnElement.
        foreach (AvaloniaProperty property in new AvaloniaProperty[]
        {
            Visual.BoundsProperty, Visual.IsVisibleProperty, Visual.OpacityProperty, Visual.RenderTransformProperty, Visual.ClipProperty, TopLevel.ActualTransparencyLevelProperty,
            Border.BackgroundProperty, Border.BorderBrushProperty, Panel.BackgroundProperty, Avalonia.Controls.Shapes.Shape.FillProperty, TextBlock.TextProperty, Avalonia.Controls.Image.SourceProperty,
            TranslateTransform.XProperty, TranslateTransform.YProperty, ScaleTransform.ScaleXProperty, ScaleTransform.ScaleYProperty,
        }) property.Changed.Subscribe(new Changes());
    }

    private sealed class Changes : IObserver<AvaloniaPropertyChangedEventArgs>
    {
        public void OnNext(AvaloniaPropertyChangedEventArgs value) => Later();
        public void OnCompleted() { }
        public void OnError(Exception error) { }
    }

    // Selama ada animasi, dihitung paling sering 25 kali per detik. Hitungan terakhir selalu sesudah gerakannya selesai.
    internal static void Later()
    {
        if (_waiting || Known.Count == 0) return;
        _waiting = true;
        DispatcherTimer.RunOnce(() =>
        {
            _waiting = false;
            foreach (var window in Known.Keys.ToList()) if (window.IsVisible) Apply(window);
        }, Pause);
    }

    private static void Apply(Window window)
    {
        // Tanpa compositor tidak ada tembus pandang: bagian kosongnya tampil hitam, jadi jendelanya ikut dipotong.
        bool cut = window.ActualTransparencyLevel != WindowTransparencyLevel.Transparent;
        var parts = Parts(window, cut ? (byte)8 : (byte)1).Select(p => PixelRect.FromRect(p, window.RenderScaling)).Distinct().ToArray();
        var (before, was) = Known[window];
        if (was == cut && before.AsSpan().SequenceEqual(parts)) return;
        Known[window] = (parts, cut);
        OverlayWindow.Shape(window.Id, [.. parts.Select(p => new ScreenRect(p.X, p.Y, p.Width, p.Height))], cut);
    }

    /// <summary>Kotak semua yang tergambar, dalam satuan jendela.</summary>
    /// <param name="least">Alfa terkecil yang dianggap tergambar. Alfa 1 dipakai untuk area yang tidak terlihat tetapi harus menerima mouse.</param>
    internal static List<Rect> Parts(Window window, byte least = 1)
    {
        var found = new List<Rect>();
        var all = new Rect(window.ClientSize);
        if (Seen(window.Background, least)) found.Add(all);
        else foreach (var child in window.GetVisualChildren()) Collect(child, Matrix.Identity, all, least, found);
        return found;
    }

    private static void Collect(Visual visual, Matrix above, Rect clip, byte least, List<Rect> found)
    {
        if (!visual.IsVisible || visual.Opacity * 255 < 1) return;
        var own = new Rect(visual.Bounds.Size);
        var place = Matrix.CreateTranslation(visual.Bounds.Position) * above;
        if (visual.RenderTransform is { } transform)
        {
            var origin = visual.RenderTransformOrigin.ToPixels(visual.Bounds.Size);
            place = Matrix.CreateTranslation(-origin.X, -origin.Y) * transform.Value * Matrix.CreateTranslation(origin.X, origin.Y) * place;
        }
        if (visual.ClipToBounds) clip = clip.Intersect(own.TransformToAABB(place));
        if (visual.Clip is { } shape) clip = clip.Intersect(shape.Bounds.TransformToAABB(place));
        if (clip.Width <= 0 || clip.Height <= 0) return;
        foreach (var part in Painted(visual, own, least))
        {
            var area = part.TransformToAABB(place).Intersect(clip);
            if (area.Width <= 0 || area.Height <= 0 || found.Any(f => f.Contains(area))) continue;
            found.RemoveAll(area.Contains);
            found.Add(area);
        }
        foreach (var child in visual.GetVisualChildren()) Collect(child, place, clip, least, found);
    }

    private static IEnumerable<Rect> Painted(Visual visual, Rect own, byte least) => visual switch
    {
        DrawnElement drawn => drawn.Painted(least) is { Width: > 0 } area ? [area] : [],
        Border b => Framed(own, b.Background, b.BorderBrush, b.BorderThickness, least),
        ContentPresenter p => Framed(own, p.Background, p.BorderBrush, p.BorderThickness, least),
        Avalonia.Controls.Shapes.Shape s => (Seen(s.Fill, least) || Seen(s.Stroke, least)) && s.RenderedGeometry is { } drawn ? [drawn.Bounds.Inflate(Seen(s.Stroke, least) ? s.StrokeThickness / 2 : 0)] : [],
        Panel p => Seen(p.Background, least) ? [own] : [],
        TextBlock t => Seen(t.Background, least) || (t.Text is { Length: > 0 } || t.Inlines is { Count: > 0 }) && Seen(t.Foreground, least) ? [own] : [],
        Avalonia.Controls.Image { Source: not null } => [own],
        _ => [],
    };

    private static Rect[] Framed(Rect own, IBrush? fill, IBrush? line, Thickness thick, byte least)
    {
        if (Seen(fill, least)) return [own];
        if (!Seen(line, least)) return [];
        Rect[] sides = [new(0, 0, own.Width, thick.Top), new(0, own.Height - thick.Bottom, own.Width, thick.Bottom), new(0, 0, thick.Left, own.Height), new(own.Width - thick.Right, 0, thick.Right, own.Height)];
        return [.. sides.Where(s => s.Width > 0 && s.Height > 0)];
    }

    internal static bool Seen(IBrush? brush, byte least) => brush switch
    {
        null => false,
        ISolidColorBrush solid => solid.Color.A * solid.Opacity >= least,
        IGradientBrush gradient => gradient.GradientStops.Any(s => s.Color.A * gradient.Opacity >= least),
        _ => brush.Opacity > 0,
    };
}
