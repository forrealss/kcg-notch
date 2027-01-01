using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;
using Lekuk.App.Ui;

namespace Lekuk.App.Spotlight;

/// <summary>Bayangan lembut di bawah Spotlight, sekaligus penggerak tinggi panelnya. Digambar sebagai garis bertingkat, jauh lebih ringan daripada efek buram.</summary>
public sealed class SpotlightShade : DrawnElement
{
    public const double Room = 44;
    private const int Rings = 34;
    private static readonly IEasingFunction Out = new CubicEase { EasingMode = EasingMode.EaseOut };
    private static readonly DependencyProperty ExtentProperty = DependencyProperty.Register("Extent", typeof(double), typeof(SpotlightShade),
        new PropertyMetadata(0.0, (d, e) => { if (d is SpotlightShade me) me.Move((double)e.NewValue); }));

    private double _width, _corner, _height;
    private Pen[] _pens = [];
    private Brush _core = Brushes.Transparent;

    public SpotlightShade() => IsHitTestVisible = false;

    /// <summary>Tinggi panelnya berubah.</summary>
    public event Action<double>? Moved;

    public void Dress(double width, double corner, bool light)
    {
        (_width, _corner) = (width, corner);
        double most = light ? 34 : 74;
        _core = Ink(most);
        _pens = [.. Enumerable.Range(0, Rings).Select(i => new Pen(Ink(most * Math.Pow(1 - (i + 1) / (double)(Rings + 1), 2.4)), 1.15))];
        foreach (var pen in _pens) pen.Freeze();
        InvalidateVisual();
    }

    public void Grow(double height, bool now)
    {
        if (now) this.Play(ExtentProperty, height, 0); else this.Play(ExtentProperty, height, 190, Out);
    }

    private void Move(double height)
    {
        _height = height;
        Moved?.Invoke(height);
        InvalidateVisual();
    }

    protected override void OnRender(DrawingContext dc)
    {
        if (_height <= 0) return;
        const double down = 9;
        var area = new Rect(Room, Room + down, _width, _height);
        double corner = Math.Min(_corner, _height / 2);
        dc.DrawRoundedRectangle(_core, null, area, corner, corner);
        for (int i = 0; i < _pens.Length; i++)
        {
            double by = i + 0.5;
            dc.DrawRoundedRectangle(null, _pens[i], new Rect(area.X - by, area.Y - by, area.Width + by * 2, area.Height + by * 2), corner + by, corner + by);
        }
    }

    private static Brush Ink(double alpha)
    {
        var brush = new SolidColorBrush(Color.FromArgb((byte)Math.Round(alpha), 0, 0, 0));
        brush.Freeze();
        return brush;
    }
}
