using System.Globalization;
using System.Runtime.InteropServices;
using Avalonia.Media.TextFormatting;
using Avalonia.Platform;
using Raw = Avalonia.Media;

namespace System.Windows.Media
{
    /// <summary>Menggambar dengan urutan dan nama WPF, termasuk Push dan Pop.</summary>
    public sealed class DrawingContext(Raw.DrawingContext raw) : IDisposable
    {
        private readonly Stack<(IDisposable Undo, Matrix At, Rect? Clip)> _pushed = [];
        private Matrix _at = Matrix.Identity;
        private Rect? _clip;
        public Raw.DrawingContext Raw => raw;
        internal IDisposable? Owner { get; init; }
        /// <summary>Mencatat letak semua yang digambar, bila diminta.</summary>
        internal List<(IBrush? Fill, IBrush? Line, Rect Area)>? Painted { get; init; }
        private void Mark(IBrush? fill, IPen? pen, Rect area)
        {
            if (Painted is null) return;
            area = area.Inflate((pen?.Thickness ?? 0) / 2).TransformToAABB(_at);
            Painted.Add((fill, pen?.Brush, _clip is { } clip ? area.Intersect(clip) : area));
        }
        private void Push(IDisposable undo) => _pushed.Push((undo, _at, _clip));

        public void DrawRectangle(IBrush? fill, IPen? pen, Rect area) { Mark(fill, pen, area); raw.DrawRectangle(fill, pen, area); }
        public void DrawRoundedRectangle(IBrush? fill, IPen? pen, Rect area, double rx, double ry) { Mark(fill, pen, area); raw.DrawRectangle(fill, pen, area, Math.Max(0, Math.Min(rx, area.Width / 2)), Math.Max(0, Math.Min(ry, area.Height / 2))); }
        public void DrawEllipse(IBrush? fill, IPen? pen, Point center, double rx, double ry) { if (rx <= 0 || ry <= 0) return; Mark(fill, pen, new(center.X - rx, center.Y - ry, rx * 2, ry * 2)); raw.DrawEllipse(fill, pen, center, rx, ry); }
        public void DrawLine(IPen pen, Point from, Point to) { Mark(null, pen, new Rect(from, to).Normalize()); raw.DrawLine(pen, from, to); }
        public void DrawGeometry(IBrush? fill, IPen? pen, Geometry shape) { if (Painted is not null) Mark(fill, pen, shape.Bounds); raw.DrawGeometry(fill, pen, shape); }
        public void DrawText(Raw.FormattedText text, Point at) { Mark(Avalonia.Media.Brushes.White, null, new(at.X, at.Y, text.Width, text.Height)); raw.DrawText(text, at); }
        public void DrawImage(IImage? image, Rect area) { if (image is null) return; Mark(Avalonia.Media.Brushes.White, null, area); raw.DrawImage(image, new Rect(image.Size), area); }
        public void PushOpacity(double opacity) => Push(raw.PushOpacity(opacity));
        public void PushClip(Geometry shape) { Push(raw.PushGeometryClip(shape)); var area = shape.Bounds.TransformToAABB(_at); _clip = _clip is { } clip ? clip.Intersect(area) : area; }
        public void PushTransform(Transform transform) { Push(raw.PushTransform(transform.Value)); _at = transform.Value * _at; }
        public void PushOpacityMask(IBrush mask, Rect area) => Push(raw.PushOpacityMask(mask, area));
        public void Pop() { (var undo, _at, _clip) = _pushed.Pop(); undo.Dispose(); }
        public void Dispose() { while (_pushed.Count > 0) Pop(); Owner?.Dispose(); }
    }

    public sealed class StreamGeometry : Raw.StreamGeometry
    {
        public new Context Open() => new(base.Open());

        public sealed class Context(Raw.StreamGeometryContext raw) : IDisposable
        {
            private bool _open, _closed;
            public void BeginFigure(Point at, bool filled, bool closed)
            {
                End();
                raw.BeginFigure(at, filled);
                (_open, _closed) = (true, closed);
            }
            private void End() { if (_open) raw.EndFigure(_closed); _open = false; }
            public void LineTo(Point to, bool stroked, bool smooth) => raw.LineTo(to, stroked);
            public void PolyLineTo(IEnumerable<Point> points, bool stroked, bool smooth) { foreach (var p in points) raw.LineTo(p, stroked); }
            public void ArcTo(Point to, Size size, double angle, bool large, SweepDirection way, bool stroked, bool smooth) => raw.ArcTo(to, size, angle, large, way, stroked);
            public void QuadraticBezierTo(Point control, Point to, bool stroked, bool smooth) => raw.QuadraticBezierTo(control, to, stroked);
            public void BezierTo(Point a, Point b, Point to, bool stroked, bool smooth) => raw.CubicBezierTo(a, b, to, stroked);
            public void Dispose() { End(); raw.Dispose(); }
        }
    }

    public sealed class FormattedText(string text, CultureInfo culture, FlowDirection way, Typeface face, double size, IBrush? brush, double pixels = 1) : Raw.FormattedText(text, culture, way, face, Math.Max(0.01, size), brush) { public double Pixels => pixels; }

    public enum BitmapScalingMode { Unspecified, LowQuality, HighQuality, NearestNeighbor, Linear = 1, Fant = 2 }
    public enum RenderingBias { Performance, Quality }
    public static class FontWeights { public static FontWeight Normal => FontWeight.Normal; public static FontWeight Medium => FontWeight.Medium; public static FontWeight SemiBold => FontWeight.SemiBold; public static FontWeight Bold => FontWeight.Bold; public static FontWeight Light => FontWeight.Light; public static FontWeight ExtraBold => FontWeight.ExtraBold; public static FontWeight Black => FontWeight.Black; }
    public static class FontStyles { public static FontStyle Normal => FontStyle.Normal; public static FontStyle Italic => FontStyle.Italic; }
    public static class FontStretches { public static FontStretch Normal => FontStretch.Normal; }

    public static class RenderOptions
    {
        public static void SetBitmapScalingMode(AvaloniaObject target, BitmapScalingMode mode)
        {
            if (target is Visual visual) Raw.RenderOptions.SetBitmapInterpolationMode(visual, mode switch { BitmapScalingMode.NearestNeighbor => BitmapInterpolationMode.None, BitmapScalingMode.LowQuality => BitmapInterpolationMode.LowQuality, _ => BitmapInterpolationMode.HighQuality });
        }
        public static BitmapScalingMode GetBitmapScalingMode(AvaloniaObject target) => target is Visual v && Raw.RenderOptions.GetBitmapInterpolationMode(v) == BitmapInterpolationMode.None ? BitmapScalingMode.NearestNeighbor : BitmapScalingMode.HighQuality;
    }

    public static class PixelFormats { public static PixelFormat Pbgra32 => PixelFormat.Bgra8888; public static PixelFormat Bgra32 => PixelFormat.Bgra8888; public static PixelFormat Bgr32 => PixelFormat.Bgra8888; }

    /// <summary>Gambar yang dibuat di memori, lalu dirender ke bitmap.</summary>
    public sealed class DrawingVisual : Avalonia.Controls.Control
    {
        private DrawingGroup? _drawing;
        public DrawingContext RenderOpen() { _drawing = new(); var raw = _drawing.Open(); return new(raw) { Owner = raw }; }
        // Tanpa ukuran, Avalonia menganggapnya di luar gambar dan melewatkannya.
        public DrawingVisual() => Arrange(new Rect(0, 0, 32768, 32768));
        public override void Render(Raw.DrawingContext context) => _drawing?.Draw(context);
    }

    public sealed class EllipseGeometry : Raw.EllipseGeometry
    {
        public EllipseGeometry(Point center, double rx, double ry) => (Center, RadiusX, RadiusY) = (center, rx, ry);
        public EllipseGeometry(Rect area) : base(area) { }
    }

    public static class ColorConverter { public static object ConvertFromString(string text) => Color.Parse(text); }

    public static class MediaNames
    {
        private sealed class Units { public BrushMappingMode Port = BrushMappingMode.RelativeToBoundingBox, Box = BrushMappingMode.RelativeToBoundingBox; public Rect? PortRect, BoxRect; }
        private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<TileBrush, Units> Of = [];

        extension(IBrush brush) { public void Freeze() { } public bool IsFrozen => true; }
        extension(Geometry shape) { public void Freeze() { } }
        extension(IPen pen) { public void Freeze() { } }
        extension(Pen pen)
        {
            public PenLineCap StartLineCap { get => pen.LineCap; set => pen.LineCap = value; }
            public PenLineCap EndLineCap { get => pen.LineCap; set => pen.LineCap = value; }
            public PenLineCap DashCap { get => pen.LineCap; set => pen.LineCap = value; }
        }
        extension(IImage image) { public void Freeze() { } public double Width => image.Size.Width; public double Height => image.Size.Height; }
        extension(Transform transform) { public void Freeze() { } }
        extension(BlurEffect effect) { public RenderingBias RenderingBias { set { } } }
        extension(DropShadowEffect effect) { public RenderingBias RenderingBias { set { } } }
        extension(SweepDirection) { public static SweepDirection Counterclockwise => SweepDirection.CounterClockwise; }

        extension(TileBrush brush)
        {
            public BrushMappingMode ViewportUnits { get => Of.GetOrCreateValue(brush).Port; set { Of.GetOrCreateValue(brush).Port = value; Place(brush); } }
            public Rect Viewport { get => Of.GetOrCreateValue(brush).PortRect ?? new Rect(0, 0, 1, 1); set { Of.GetOrCreateValue(brush).PortRect = value; Place(brush); } }
            public BrushMappingMode ViewboxUnits { get => Of.GetOrCreateValue(brush).Box; set { Of.GetOrCreateValue(brush).Box = value; Place(brush); } }
            public Rect Viewbox { get => Of.GetOrCreateValue(brush).BoxRect ?? new Rect(0, 0, 1, 1); set { Of.GetOrCreateValue(brush).BoxRect = value; Place(brush); } }
        }

        private static void Place(TileBrush brush)
        {
            var units = Of.GetOrCreateValue(brush);
            static RelativeRect Made(Rect r, BrushMappingMode mode) => new(r, mode == BrushMappingMode.Absolute ? RelativeUnit.Absolute : RelativeUnit.Relative);
            if (units.PortRect is { } port) brush.DestinationRect = Made(port, units.Port);
            if (units.BoxRect is { } box) brush.SourceRect = Made(box, units.Box);
        }

        extension(Rect)
        {
            public static Rect Offset(Rect r, double x, double y) => new(r.X + x, r.Y + y, r.Width, r.Height);
            public static Rect Empty => default;
            public static Rect Inflate(Rect r, double x, double y) => new(r.X - x, r.Y - y, Math.Max(0, r.Width + 2 * x), Math.Max(0, r.Height + 2 * y));
        }
        extension(Rect r) { public bool IsEmpty => r.Width <= 0 || r.Height <= 0; public Point Location => r.Position; public bool IntersectsWith(Rect other) => r.Intersects(other); }
        extension(Point p) { public double Length => Math.Sqrt(p.X * p.X + p.Y * p.Y); }
        extension(FontFamily family) { public string Source => family.Name; }
    }
}

namespace System.Windows.Media.Imaging
{
    using Lekuk.Platform;

    /// <summary>Gambar yang isinya diganti terus, misalnya kamera.</summary>
    public sealed class WriteableBitmap(int width, int height, double dpiX, double dpiY, PixelFormat format, object? palette) : Avalonia.Media.Imaging.WriteableBitmap(new PixelSize(width, height), new Vector(dpiX, dpiY), format, Avalonia.Platform.AlphaFormat.Opaque)
    {
        public object? Palette => palette;
        public void WritePixels(PixelRect area, byte[] pixels, int stride, int offset)
        {
            using var frame = Lock();
            for (int y = 0; y < area.Height; y++) Marshal.Copy(pixels, offset + y * stride, frame.Address + (area.Y + y) * frame.RowBytes + area.X * 4, area.Width * 4);
        }
    }

    public static class BitmapNames
    {
        /// <param name="alpha">Bentuk alfanya; gambar tanpa alfa dianggap penuh.</param>
        internal static Bitmap Make(int width, int height, byte[] pixels, int stride, AlphaFormat alpha)
        {
            var made = new Avalonia.Media.Imaging.WriteableBitmap(new PixelSize(width, height), new Vector(96, 96), PixelFormat.Bgra8888, alpha);
            using var frame = made.Lock();
            for (int y = 0; y < height; y++) Marshal.Copy(pixels, y * stride, frame.Address + y * frame.RowBytes, Math.Min(width * 4, pixels.Length - y * stride));
            return made;
        }

        extension(Bitmap)
        {
            public static Bitmap Create(int width, int height, double dpiX, double dpiY, PixelFormat format, object? palette, byte[] pixels, int stride) => Make(width, height, pixels, stride, AlphaFormat.Premul);
        }

        extension(Bitmap image)
        {
            public int PixelWidth => image.PixelSize.Width;
            public int PixelHeight => image.PixelSize.Height;

            public byte[] Read()
            {
                int width = image.PixelSize.Width, height = image.PixelSize.Height;
                var pixels = new byte[width * height * 4];
                using var copy = new Avalonia.Media.Imaging.WriteableBitmap(image.PixelSize, new Vector(96, 96), PixelFormat.Bgra8888, AlphaFormat.Premul);
                using (var frame = copy.Lock())
                {
                    image.CopyPixels(frame);
                    for (int y = 0; y < height; y++) Marshal.Copy(frame.Address + y * frame.RowBytes, pixels, y * width * 4, width * 4);
                }
                return pixels;
            }

            public void CopyPixels(byte[] pixels, int stride, int offset) => image.Read().AsSpan().CopyTo(pixels.AsSpan(offset));
        }

        internal static Bitmap? From(IconPixels? p) => p is null ? null : Make(p.Width, p.Height, p.Data, p.Width * 4, AlphaFormat.Premul);
    }

    public sealed class BitmapFrame { internal Bitmap Image = null!; public static BitmapFrame Create(Bitmap image) => new() { Image = image }; }
    public abstract class BitmapEncoder
    {
        public List<BitmapFrame> Frames { get; } = [];
        public abstract void Save(IO.Stream to);
    }
    public sealed class PngBitmapEncoder : BitmapEncoder { public override void Save(IO.Stream to) => Frames[0].Image.Save(to, new PngBitmapEncoderOptions()); }
    public sealed class JpegBitmapEncoder : BitmapEncoder { public int QualityLevel { get; set; } = 90; public override void Save(IO.Stream to) => Frames[0].Image.Save(to, new JpegBitmapEncoderOptions { Quality = QualityLevel }); }
}
