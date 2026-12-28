using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace Lekuk.App.Linux;

/// <summary>Bentuk notch, sama dengan versi Windows. Progress (0 tertutup, 1 terbuka) menggerakkannya di antara dua ukuran.</summary>
public sealed class NotchShape : Control
{
    public double Progress { get; set => Set(ref field, value); }
    public double ClosedWidth { get; set => Set(ref field, value); } = 204;
    public double ClosedHeight { get; set => Set(ref field, value); } = 34;
    public double OpenWidth { get; set => Set(ref field, value); } = 700;
    public double OpenHeight { get; set => Set(ref field, value); } = 208;
    public bool Floating { get; init; }
    public IBrush? Fill { get; init; }

    // Tingginya sedikit menyusul lebarnya, jadi notch terasa mengalir turun, bukan sekadar membesar.
    public Size Current => new(Math.Max(0, Lerp(ClosedWidth, OpenWidth)), Math.Max(0, ClosedHeight + (OpenHeight - ClosedHeight) * (Progress is > 0 and < 1 ? Math.Pow(Progress, 1.3) : Progress)));

    /// <summary>Lengkung kecil di kiri dan kanan yang menyambungkan notch ke tepi layar.</summary>
    public double Shoulder => Floating ? 0 : Math.Min(Lerp(7, 14), Current.Height / 2);

    public override void Render(DrawingContext context)
    {
        var (w, h) = Current;
        double left = (Bounds.Width - w) / 2;
        if (Floating) context.DrawRectangle(Fill, null, new Rect(left, 0, w, h), Math.Max(0, Lerp(ClosedHeight / 2, 30)), Math.Max(0, Lerp(ClosedHeight / 2, 30)));
        else context.DrawGeometry(Fill, null, Outline(left, w, h));
    }

    private StreamGeometry Outline(double left, double w, double h)
    {
        double shoulder = Shoulder, r = Math.Min(Lerp(13, 28), h / 2), right = left + w;
        var shape = new StreamGeometry();
        using var c = shape.Open();
        c.BeginFigure(new Point(left - shoulder, 0), true);
        c.QuadraticBezierTo(new Point(left, 0), new Point(left, shoulder));
        c.LineTo(new Point(left, h - r));
        c.ArcTo(new Point(left + r, h), new Size(r, r), 0, false, SweepDirection.CounterClockwise);
        c.LineTo(new Point(right - r, h));
        c.ArcTo(new Point(right, h - r), new Size(r, r), 0, false, SweepDirection.CounterClockwise);
        c.LineTo(new Point(right, shoulder));
        c.QuadraticBezierTo(new Point(right, 0), new Point(right + shoulder, 0));
        c.EndFigure(true);
        return shape;
    }

    private double Lerp(double a, double b) => a + (b - a) * Progress;

    private void Set(ref double field, double value)
    {
        if (field == value) return;
        field = value;
        InvalidateVisual();
    }
}
