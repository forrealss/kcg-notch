using Avalonia.Media;
using Lekuk.Core;

namespace Lekuk.App.Linux;

/// <summary>Warna notch, dihitung dari pengaturan yang sama dengan versi Windows.</summary>
public sealed class Palette
{
    public static readonly IBrush Red = new SolidColorBrush(Color.FromRgb(0xFF, 0x45, 0x3A)).ToImmutable();

    public Palette(AppSettings s, bool systemIsLight)
    {
        var tone = SurfaceTone.From(s, s.Theme == NotchTheme.Light || (s.Theme == NotchTheme.Windows && systemIsLight));
        byte alpha = (byte)Math.Round(255 * s.OpacityPercent / 100.0);
        IsLight = tone.IsLight;
        Surface = tone.Top == tone.Bottom ? Solid(tone.Top, alpha) : new LinearGradientBrush
        {
            StartPoint = new(0.35, 0, Avalonia.RelativeUnit.Relative), EndPoint = new(0.65, 1, Avalonia.RelativeUnit.Relative),
            GradientStops = { new(ToColor(tone.Top, alpha), 0), new(ToColor(tone.Bottom, alpha), 1) },
        }.ToImmutable();
        (Text, Dim, Accent, AccentText) = (Solid(tone.Text), Solid(tone.TextDim), Solid(Rgb.Parse(s.Accent)), Solid(tone.AccentText));
        AccentColor = ToColor(tone.AccentText, 255);
        var ink = IsLight ? new Rgb(0, 0, 0) : new Rgb(255, 255, 255);
        (Soft, Track) = (Solid(ink, 0x1E), Solid(ink, 0x2C));
    }

    public bool IsLight { get; }
    public IBrush Surface { get; }
    public IBrush Text { get; }
    public IBrush Dim { get; }
    public IBrush Accent { get; }
    public IBrush AccentText { get; }
    public Color AccentColor { get; }
    public IBrush Soft { get; }
    public IBrush Track { get; }

    private static Color ToColor(Rgb c, byte alpha) => Color.FromArgb(alpha, c.R, c.G, c.B);
    private static IBrush Solid(Rgb c, byte alpha = 255) => new SolidColorBrush(ToColor(c, alpha)).ToImmutable();
}
