using System.Runtime.InteropServices;
using System.Windows.Media.Imaging;
using Lekuk.Platform;
using SkiaSharp;

namespace Lekuk.App.Ui;

/// <summary>Membaca dan menyusun gambar dengan Skia, tanpa menyentuh elemen tampilan, jadi aman dari thread mana pun.</summary>
public static class Images
{
    private static readonly SKSamplingOptions Smooth = new(SKFilterMode.Linear, SKMipmapMode.Linear);

    /// <summary>Gambar tegak sesuai arah kamera, tidak lebih besar dari aslinya. Null bila data bukan gambar yang dikenali.</summary>
    /// <param name="width">Lebar yang dibutuhkan, dalam piksel.</param>
    public static BitmapSource? Decode(byte[]? bytes, int width)
    {
        if (bytes is null || bytes.Length == 0) return null;
        using var stream = new MemoryStream(bytes, false);
        return Wrap(Read(stream, width));
    }

    public static BitmapSource? DecodeFile(string path, int width)
    {
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        return Wrap(Read(stream, width));
    }

    private static SKBitmap? Read(Stream source, int width)
    {
        using var codec = SKCodec.Create(source);
        if (codec is null || codec.Info is not { Width: > 0, Height: > 0 } info || (long)info.Width * info.Height > 400_000_000) return null;
        bool sideways = codec.EncodedOrigin is SKEncodedOrigin.LeftTop or SKEncodedOrigin.RightTop or SKEncodedOrigin.RightBottom or SKEncodedOrigin.LeftBottom;
        int full = sideways ? info.Height : info.Width;
        double scale = width > 0 && width < full ? width / (double)full : 1;
        // JPEG besar langsung dibaca kecil, jadi memorinya tidak perlu menampung foto utuh.
        var size = scale < 1 ? codec.GetScaledDimensions((float)scale) : info.Size;
        using var raw = new SKBitmap(new SKImageInfo(size.Width, size.Height, SKColorType.Bgra8888, SKAlphaType.Premul));
        if (codec.GetPixels(raw.Info, raw.GetPixels()) is not (SKCodecResult.Success or SKCodecResult.IncompleteInput)) return null;
        int w = Math.Max(1, (int)Math.Round(info.Width * scale)), h = Math.Max(1, (int)Math.Round(info.Height * scale));
        var made = new SKBitmap(new SKImageInfo(sideways ? h : w, sideways ? w : h, SKColorType.Bgra8888, SKAlphaType.Premul));
        using var canvas = new SKCanvas(made);
        canvas.Clear();
        switch (codec.EncodedOrigin)
        {
            case SKEncodedOrigin.BottomRight or SKEncodedOrigin.BottomLeft: canvas.RotateDegrees(180, w / 2f, h / 2f); break;
            case SKEncodedOrigin.RightTop or SKEncodedOrigin.LeftTop: canvas.Translate(h, 0); canvas.RotateDegrees(90); break;
            case SKEncodedOrigin.LeftBottom or SKEncodedOrigin.RightBottom: canvas.Translate(0, w); canvas.RotateDegrees(270); break;
        }
        using var image = SKImage.FromBitmap(raw);
        canvas.DrawImage(image, new SKRect(0, 0, w, h), Smooth);
        return made;
    }

    /// <summary>Ukuran gambar setelah ditegakkan.</summary>
    public static (int Width, int Height)? Measure(byte[] bytes)
    {
        using var stream = new MemoryStream(bytes, false);
        using var codec = SKCodec.Create(stream);
        if (codec is null) return null;
        return codec.EncodedOrigin >= SKEncodedOrigin.LeftTop ? (codec.Info.Height, codec.Info.Width) : (codec.Info.Width, codec.Info.Height);
    }

    /// <summary>Memotong bagian tengah supaya gambar memenuhi ukuran ini, lalu mengambil pikselnya.</summary>
    public static byte[] Fill(BitmapSource image, int width, int height) => Compose(width, height, (canvas, picture) => Draw(canvas, picture, width, height, Math.Max(width / (double)picture.Width, height / (double)picture.Height)), image);

    /// <summary>Gambar utuh di tengah; sisa tempatnya diisi salinan buramnya sendiri.</summary>
    public static byte[] Whole(BitmapSource image, int width, int height)
    {
        const int small = 320;
        int low = Math.Max(1, small * height / width);
        var pixels = Fill(image, small, low);
        Core.Desk.Blur.Soften(pixels, small, low, 14);
        return Compose(width, height, (canvas, picture) =>
        {
            using var soft = Load(pixels, small, low);
            using var back = SKImage.FromBitmap(soft);
            canvas.DrawImage(back, new SKRect(0, 0, width, height), Smooth);
            canvas.DrawColor(new SKColor(0, 0, 0, 0x48), SKBlendMode.SrcOver);
            Draw(canvas, picture, width, height, Math.Min(width / (double)picture.Width, height / (double)picture.Height));
        }, image);
    }

    private static void Draw(SKCanvas canvas, SKImage picture, int width, int height, double scale)
    {
        float w = (float)(picture.Width * scale), h = (float)(picture.Height * scale), x = (width - w) / 2, y = (height - h) / 2;
        canvas.DrawImage(picture, new SKRect(x, y, x + w, y + h), Smooth);
    }

    private static byte[] Compose(int width, int height, Action<SKCanvas, SKImage> draw, BitmapSource image)
    {
        using var source = Load(Pixels(image), image.PixelSize.Width, image.PixelSize.Height);
        using var picture = SKImage.FromBitmap(source);
        using var made = new SKBitmap(new SKImageInfo(width, height, SKColorType.Bgra8888, SKAlphaType.Premul));
        using (var canvas = new SKCanvas(made)) { canvas.Clear(); draw(canvas, picture); }
        return made.Bytes;
    }

    private static SKBitmap Load(byte[] pixels, int width, int height)
    {
        var made = new SKBitmap(new SKImageInfo(width, height, SKColorType.Bgra8888, SKAlphaType.Premul));
        Marshal.Copy(pixels, 0, made.GetPixels(), width * height * 4);
        return made;
    }

    public static byte[] Pixels(BitmapSource image) => image.Read();

    public static byte[] Solid(BitmapSource image) => image.Read();

    public static BitmapSource Scale(BitmapSource image, double x, double y)
    {
        int width = Math.Max(1, (int)Math.Round(image.PixelSize.Width * x)), height = Math.Max(1, (int)Math.Round(image.PixelSize.Height * y));
        var pixels = Compose(width, height, (canvas, picture) => canvas.DrawImage(picture, new SKRect(0, 0, width, height), Smooth), image);
        return BitmapNames.Make(width, height, pixels, width * 4, Avalonia.Platform.AlphaFormat.Premul);
    }

    public static BitmapSource Crop(BitmapSource image, int x, int y, int width, int height)
    {
        var all = image.Read();
        int stride = image.PixelSize.Width * 4;
        var part = new byte[width * height * 4];
        for (int row = 0; row < height; row++) Buffer.BlockCopy(all, (y + row) * stride + x * 4, part, row * width * 4, width * 4);
        return BitmapNames.Make(width, height, part, width * 4, Avalonia.Platform.AlphaFormat.Premul);
    }

    public static BitmapSource FromPixels(byte[] pixels, int width, int height)
    {
        var solid = (byte[])pixels.Clone();
        for (int i = 3; i < solid.Length; i += 4) solid[i] = 255;
        return BitmapNames.Make(width, height, solid, width * 4, Avalonia.Platform.AlphaFormat.Premul);
    }

    private static BitmapSource? Wrap(SKBitmap? made)
    {
        if (made is null) return null;
        using (made) return BitmapNames.Make(made.Width, made.Height, made.Bytes, made.RowBytes, Avalonia.Platform.AlphaFormat.Premul);
    }

    /// <summary>Gambar apa pun, termasuk SVG, untuk ikon tema desktop dan gambar mini.</summary>
    /// <param name="size">Sisi terpanjangnya; 0 berarti ukuran asli.</param>
    public static IconPixels? Icon(string path, int size)
    {
        try
        {
            if (Path.GetExtension(path).Equals(".svg", StringComparison.OrdinalIgnoreCase)) return SvgImage.Pixels(File.ReadAllText(path), Math.Max(16, size));
            using var stream = File.OpenRead(path);
            using var made = Read(stream, size);
            return made is null ? null : new(made.Width, made.Height, made.Bytes);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException) { return null; }
    }
}
