using System.Windows.Media.Imaging;
using Lekuk.Core.Docking;
using Lekuk.Platform;
using SkiaSharp;
using Svg.Skia;

namespace Lekuk.App.Ui;

internal static class SvgImage
{
    public static BitmapSource? Read(string text, int pixels) => BitmapNames.From(Pixels(text, pixels));

    internal static IconPixels? Pixels(string text, int pixels)
    {
        using var svg = new SKSvg();
        if (svg.FromSvg(SvgText.Clean(text)) is not { CullRect: { Width: > 0, Height: > 0 } bounds } picture) return null;
        float scale = pixels / Math.Max(bounds.Width, bounds.Height);
        using var made = new SKBitmap(new SKImageInfo(pixels, pixels, SKColorType.Bgra8888, SKAlphaType.Premul));
        using (var canvas = new SKCanvas(made))
        {
            canvas.Clear();
            canvas.Translate((pixels - bounds.Width * scale) / 2 - bounds.Left * scale, (pixels - bounds.Height * scale) / 2 - bounds.Top * scale);
            canvas.Scale(scale);
            canvas.DrawPicture(picture);
        }
        return new(pixels, pixels, made.Bytes);
    }
}
