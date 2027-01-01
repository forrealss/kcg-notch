using System.Collections.Concurrent;
using Avalonia.Media.TextFormatting;

namespace Lekuk.App.Ui;

/// <summary>Menaruh teks di dalam LineHeight seperti WPF: jarak ke garis dasarnya ikut diperkecil atau diperbesar sebanding. Avalonia membaginya berbeda, jadi angka besar turun beberapa piksel.</summary>
internal static class LineFit
{
    private static readonly AttachedProperty<double> ByProperty = AvaloniaProperty.RegisterAttached<TextBlock, double>("By", typeof(LineFit));
    private static readonly ConcurrentDictionary<(Typeface, double, double), double> Known = new();
    private static bool _watching;

    public static void Watch()
    {
        if (_watching) return;
        _watching = true;
        foreach (AvaloniaProperty p in new AvaloniaProperty[] { TextBlock.LineHeightProperty, TextBlock.FontSizeProperty, TextBlock.FontFamilyProperty, TextBlock.FontWeightProperty })
            p.Changed.AddClassHandler<TextBlock>((text, _) => Fit(text));
    }

    private static void Fit(TextBlock text)
    {
        if (text.GetType() != typeof(TextBlock)) return;
        double height = text.LineHeight, size = text.FontSize, before = text.GetValue(ByProperty);
        double by = double.IsNaN(height) || height <= 0 || size <= 0 ? 0 : Known.GetOrAdd((new(text.FontFamily, text.FontStyle, text.FontWeight, text.FontStretch), size, height), static k => Shift(k.Item1, k.Item2, k.Item3));
        if (Math.Abs(by - before) < 0.05) return;
        text.SetValue(ByProperty, by);
        var pad = text.Padding;
        text.Padding = new(pad.Left, pad.Top + by - before, pad.Right, pad.Bottom - by + before);
    }

    private static double Shift(Typeface face, double size, double height)
    {
        using var natural = new TextLayout("0", face, size, null);
        using var set = new TextLayout("0", face, size, null, lineHeight: height);
        return natural.Height <= 0 ? 0 : natural.Baseline * height / natural.Height - set.Baseline;
    }
}
