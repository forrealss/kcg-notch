using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;

namespace Lekuk.App.Linux;

/// <summary>Ikon buatan sendiri pada kotak 24 x 24; huruf ikon Windows tidak ada di Linux.</summary>
public static class Icons
{
    public const string Play = "M7 4 20 12 7 20z", Pause = "M6 5h4v14H6z M14 5h4v14h-4z", Next = "M5 5 15 12 5 19z M16 5h3v14h-3z", Previous = "M19 5 9 12 19 19z M5 5h3v14H5z",
        Music = "M9 4h10v12.5a2.5 2.5 0 1 1-2-2.45V7h-6v11.5a2.5 2.5 0 1 1-2-2.45z", System = "M4 11h4v9H4z M10 4h4v16h-4z M16 14h4v6h-4z",
        Pin = "M9 3h6v6l3 4v2h-5v6h-2v-6H6v-2l3-4z", Bolt = "M13 2 5 13.5h5.5L10 22l8-12h-5.5z";

    public static PathIcon Make(string shape, double size) => new() { Data = Geometry.Parse(shape), Width = size, Height = size };
}

public static class Make
{
    public static TextBlock Text(double size, IBrush color, FontWeight weight = FontWeight.Normal) =>
        new() { FontSize = size, Foreground = color, FontWeight = weight, TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center };

    /// <param name="name">Dibacakan pembaca layar dan tampil saat ditunjuk.</param>
    public static Button IconButton(string icon, string name, IBrush color, double size = 16)
    {
        var button = new Button
        {
            Content = Icons.Make(icon, size), Foreground = color, Background = Brushes.Transparent, BorderThickness = default, Padding = new Thickness(9),
            CornerRadius = new CornerRadius(14), VerticalAlignment = VerticalAlignment.Center,
        };
        Name(button, name);
        return button;
    }

    public static void Name(Control control, string name)
    {
        AutomationProperties.SetName(control, name);
        ToolTip.SetTip(control, name);
    }
}

/// <summary>Cincin yang terisi menurut nilainya, 0 sampai 1.</summary>
public sealed class Ring(IBrush track) : Control
{
    private const double Thick = 6;
    private double _value;
    private IBrush? _color;

    public void Set(double value, IBrush color)
    {
        if (_value == value && _color == color) return;
        (_value, _color) = (Math.Clamp(value, 0, 1), color);
        InvalidateVisual();
    }

    public override void Render(DrawingContext context)
    {
        var center = new Rect(Bounds.Size).Center;
        double radius = Math.Min(Bounds.Width, Bounds.Height) / 2 - Thick / 2;
        context.DrawEllipse(null, new Pen(track, Thick), center, radius, radius);
        if (_value <= 0) return;
        var pen = new Pen(_color, Thick, lineCap: PenLineCap.Round);
        if (_value >= 0.999) { context.DrawEllipse(null, pen, center, radius, radius); return; }
        double angle = _value * 2 * Math.PI;
        var arc = new StreamGeometry();
        using (var c = arc.Open())
        {
            c.BeginFigure(center + new Vector(0, -radius), false);
            c.ArcTo(center + new Vector(radius * Math.Sin(angle), -radius * Math.Cos(angle)), new Size(radius, radius), 0, _value > 0.5, SweepDirection.Clockwise);
            c.EndFigure(false);
        }
        context.DrawGeometry(null, pen, arc);
    }
}
