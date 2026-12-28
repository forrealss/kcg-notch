using System.Windows;
using Avalonia.Controls.Templates;
using Avalonia.Markup.Xaml.MarkupExtensions;
using Avalonia.Styling;

namespace Lekuk.App.Ui;

/// <summary>Kotak contoh warna pada pilihan wallpaper.</summary>
internal static class Swatch
{
    public static IControlTemplate Template(string[] colors)
    {
        var stops = new GradientStops();
        stops.AddRange(colors.Select((c, i) => new GradientStop(Color.Parse(c), i / (colors.Length - 1.0))));
        var fill = new LinearGradientBrush { GradientStops = stops, StartPoint = RelativePoint.TopLeft, EndPoint = new RelativePoint(0.82, 0.57, RelativeUnit.Relative) };
        return new FuncControlTemplate<RadioButton>((chip, _) =>
        {
            var ring = new Border
            {
                CornerRadius = new CornerRadius(11), BorderThickness = new Thickness(2), BorderBrush = Brushes.Transparent, Padding = new Thickness(2), Background = Brushes.Transparent,
                Child = new Rectangle { Width = 34, Height = 26, RadiusX = 7, RadiusY = 7, Stroke = new SolidColorBrush(Color.FromArgb(0x60, 0x80, 0x80, 0x80)), Fill = fill },
            };
            void Paint()
            {
                string? key = chip.IsChecked == true ? "AccentFillColorDefaultBrush" : chip.IsFocused ? "TextFillColorPrimaryBrush" : chip.IsPointerOver ? "ControlStrongStrokeColorDefaultBrush" : null;
                ring.BorderBrush = key is null ? Brushes.Transparent : chip.TryFindResource(key) as IBrush ?? Brushes.Gray;
            }
            chip.PropertyChanged += (_, e) => { if (e.Property == ToggleButton.IsCheckedProperty || e.Property == Avalonia.Input.InputElement.IsPointerOverProperty || e.Property == Avalonia.Input.InputElement.IsFocusedProperty) Paint(); };
            chip.AttachedToVisualTree += (_, _) => Paint();
            Dispatcher.UIThread.Post(Paint);
            return ring;
        });
    }
}
