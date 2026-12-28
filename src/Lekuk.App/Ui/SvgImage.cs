using System.IO;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Lekuk.Core.Docking;
using SharpVectors.Converters;
using SharpVectors.Renderers.Wpf;

namespace Lekuk.App.Ui;

internal static class SvgImage
{
    // Digambar sekali menjadi piksel: gambar vektor yang rumit akan berat bila digambar ulang tiap kali ikonnya membesar.
    public static BitmapSource? Read(string text, int pixels)
    {
        var settings = new WpfDrawingSettings { IncludeRuntime = false, TextAsGeometry = true };
        using var reader = new StringReader(SvgText.Clean(text));
        using var svg = new FileSvgReader(settings);
        if (svg.Read(reader) is not { } drawing || drawing.Bounds is not { IsEmpty: false, Width: > 0, Height: > 0 } bounds) return null;
        double scale = pixels / Math.Max(bounds.Width, bounds.Height);
        var visual = new DrawingVisual();
        using (var dc = visual.RenderOpen())
        {
            dc.PushTransform(new MatrixTransform(scale, 0, 0, scale, (pixels - bounds.Width * scale) / 2 - bounds.X * scale, (pixels - bounds.Height * scale) / 2 - bounds.Y * scale));
            dc.DrawDrawing(drawing);
        }
        var image = new RenderTargetBitmap(pixels, pixels, 96, 96, PixelFormats.Pbgra32);
        image.Render(visual);
        image.Freeze();
        return image;
    }
}
