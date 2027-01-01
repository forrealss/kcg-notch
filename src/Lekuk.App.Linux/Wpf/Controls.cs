using System.Windows.Input;
using Avalonia.Interactivity;

namespace System.Windows.Controls
{
    /// <summary>Bisa dibesarkan beserta tempatnya, seperti LayoutTransform di WPF.</summary>
    public interface IZoomed { double Zoom { get; set; } }

    /// <summary>Menghitung ukuran dan letak elemen yang dibesarkan. RenderTransform milik elemennya tetap berlaku sesudahnya.</summary>
    internal sealed class Zoomer(Avalonia.Controls.Control owner)
    {
        private double _scale = 1;
        private ITransform? _own;
        private RelativePoint _origin = RelativePoint.Center;

        internal double Scale { get => _scale; set { if (_scale == value) return; _scale = value; owner.InvalidateMeasure(); Refresh(); } }
        internal ITransform? Own
        {
            get => _own;
            set
            {
                if (_own is Transform before) before.Changed -= OnChanged;
                _own = value;
                if (_own is Transform now) now.Changed += OnChanged;
                Refresh();
            }
        }
        internal RelativePoint Origin { get => _origin; set { _origin = value; Refresh(); } }

        private void OnChanged(object? sender, EventArgs e) => Refresh();

        internal void Refresh()
        {
            var size = owner.Bounds.Size * _scale;
            var at = _origin.ToPixels(size);
            var made = Matrix.CreateScale(_scale, _scale);
            if (_own is not null) made = made * Matrix.CreateTranslation(-at.X, -at.Y) * _own.Value * Matrix.CreateTranslation(at.X, at.Y);
            owner.SetCurrentValue(Visual.RenderTransformOriginProperty, RelativePoint.TopLeft);
            owner.SetCurrentValue(Visual.RenderTransformProperty, made.IsIdentity ? null : new MatrixTransform(made));
        }

        internal Size Measure(Size available, Func<Size, Size> inner)
        {
            var m = owner.Margin;
            if (_scale == 1) return inner(available);
            var want = inner((available.Deflate(m) / _scale).Inflate(m)).Deflate(m) * _scale;
            return want.Inflate(m);
        }

        /// <returns>Letak yang benar untuk ukuran yang dihitung sebelum dibesarkan.</returns>
        internal Rect? Arrange(Rect area, Action<Rect> inner)
        {
            if (_scale == 1) { inner(area); return null; }
            var m = owner.Margin;
            var free = area.Deflate(m);
            inner(new Rect(free.Size / _scale).Inflate(m));
            return new Rect(free.X + owner.Bounds.X * _scale, free.Y + owner.Bounds.Y * _scale, owner.Bounds.Width, owner.Bounds.Height);
        }
    }

    public class Grid : Avalonia.Controls.Grid, IZoomed
    {
        private readonly Zoomer _zoom;
        public Grid() => _zoom = new(this);
        protected override Type StyleKeyOverride => typeof(Avalonia.Controls.Grid);

        public double Zoom { get => _zoom.Scale; set => _zoom.Scale = value; }
        public new ITransform? RenderTransform { get => _zoom.Own; set => _zoom.Own = value; }
        public new RelativePoint RenderTransformOrigin { get => _zoom.Origin; set => _zoom.Origin = value; }
        public double ActualWidth => Bounds.Width;
        public double ActualHeight => Bounds.Height;
        public Visibility Visibility { get => IsVisible ? Visibility.Visible : Visibility.Collapsed; set => IsVisible = value == Visibility.Visible; }

        protected override Size MeasureCore(Size available) => _zoom.Measure(available, base.MeasureCore);
        protected override void ArrangeCore(Rect area) { if (_zoom.Arrange(area, base.ArrangeCore) is { } at) Bounds = at; }
        protected override void OnSizeChanged(SizeChangedEventArgs e) { base.OnSizeChanged(e); _zoom.Refresh(); }
    }

    public class UserControl : Avalonia.Controls.UserControl, IZoomed
    {
        private readonly Zoomer _zoom;
        public UserControl() => _zoom = new(this);

        protected override Type StyleKeyOverride => typeof(Avalonia.Controls.UserControl);
        public double Zoom { get => _zoom.Scale; set => _zoom.Scale = value; }
        public new ITransform? RenderTransform { get => _zoom.Own; set => _zoom.Own = value; }
        public new RelativePoint RenderTransformOrigin { get => _zoom.Origin; set => _zoom.Origin = value; }
        public double ActualWidth => Bounds.Width;
        public double ActualHeight => Bounds.Height;
        public Visibility Visibility { get => IsVisible ? Visibility.Visible : Visibility.Collapsed; set => IsVisible = value == Visibility.Visible; }

        protected override Size MeasureCore(Size available) => _zoom.Measure(available, base.MeasureCore);
        protected override void ArrangeCore(Rect area) { if (_zoom.Arrange(area, base.ArrangeCore) is { } at) Bounds = at; }
        protected override void OnSizeChanged(SizeChangedEventArgs e) { base.OnSizeChanged(e); _zoom.Refresh(); }
    }

    // Nama lengkap yang dipakai kode bersama ketika nama pendeknya tertutup properti.
    public static class Dock { public const Avalonia.Controls.Dock Top = Avalonia.Controls.Dock.Top, Bottom = Avalonia.Controls.Dock.Bottom, Left = Avalonia.Controls.Dock.Left, Right = Avalonia.Controls.Dock.Right; }
    public static class Canvas
    {
        public static void SetLeft(AvaloniaObject c, double x) => Avalonia.Controls.Canvas.SetLeft(c, x);
        public static void SetTop(AvaloniaObject c, double y) => Avalonia.Controls.Canvas.SetTop(c, y);
    }
}

namespace System.Windows.Controls.Primitives
{
    public static class PlacementMode { public const Avalonia.Controls.PlacementMode Top = Avalonia.Controls.PlacementMode.Top, Bottom = Avalonia.Controls.PlacementMode.Bottom; }
}

namespace System.Windows.Shapes
{
    public class Path : Avalonia.Controls.Shapes.Path;
    public class Ellipse : Avalonia.Controls.Shapes.Ellipse;
    public static class Shape { public static readonly AvaloniaProperty FillProperty = Avalonia.Controls.Shapes.Shape.FillProperty, StrokeProperty = Avalonia.Controls.Shapes.Shape.StrokeProperty; }

    /// <summary>Garis dari satu titik ke titik lain dengan koordinat WPF.</summary>
    public sealed class Line : Avalonia.Controls.Shapes.Shape
    {
        public double X1 { get; set; }
        public double Y1 { get; set; }
        public double X2 { get; set; }
        public double Y2 { get; set; }
        protected override Geometry CreateDefiningGeometry() => new LineGeometry(new Point(X1, Y1), new Point(X2, Y2));
    }
}

namespace System.Windows.Media
{
    public sealed class RenderingEventArgs(TimeSpan at) : EventArgs { public TimeSpan RenderingTime => at; }
}

namespace System.Windows.Automation
{
    public static class AutomationProperties { public static void SetName(Avalonia.Controls.Control c, string name) => Avalonia.Automation.AutomationProperties.SetName(c, name); }
}

namespace System.Windows.Forms { public static class SystemInformation { public static int DoubleClickTime => 500; } }

namespace System.Windows.Documents
{
    /// <summary>Tautan di dalam teks.</summary>
    public sealed class Hyperlink : Avalonia.Controls.Documents.InlineUIContainer
    {
        private readonly TextBlock _face;
        public Hyperlink(Avalonia.Controls.Documents.Inline text)
        {
            text.TextDecorations = Avalonia.Media.TextDecorations.Underline;
            _face = new Face { Cursor = Cursors.Hand, Inlines = [text], Background = Avalonia.Media.Brushes.Transparent };
            _face.PointerReleased += (s, e) => { if (e.InitialPressMouseButton == Avalonia.Input.MouseButton.Left) { e.Handled = true; Click?.Invoke(this, new RoutedEventArgs(null, this)); } };
            Child = _face;
        }
        public object? ToolTip { set => Avalonia.Controls.ToolTip.SetTip(_face, value); }
        public event EventHandler<RoutedEventArgs>? Click;

        /// <summary>Teksnya sebaris dengan teks di kiri dan kanannya.</summary>
        private sealed class Face : TextBlock
        {
            protected override Type StyleKeyOverride => typeof(TextBlock);
            protected override Size MeasureOverride(Size available)
            {
                var size = base.MeasureOverride(available);
                SetCurrentValue(BaselineOffsetProperty, TextLayout.Baseline);
                return size;
            }
        }
    }
}
