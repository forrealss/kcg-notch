using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;
using System.Windows.Shapes;

namespace Lekuk.App.Ui;

/// <summary>Kotak contoh warna pada pilihan wallpaper.</summary>
internal static class Swatch
{
    internal static ControlTemplate Template(string[] colors)
    {
        var ring = new FrameworkElementFactory(typeof(Border), "Ring");
        ring.SetValue(Border.CornerRadiusProperty, new CornerRadius(11));
        ring.SetValue(Border.BorderThicknessProperty, new Thickness(2));
        ring.SetValue(Border.BorderBrushProperty, Brushes.Transparent);
        ring.SetValue(Border.PaddingProperty, new Thickness(2));
        var fill = new FrameworkElementFactory(typeof(Rectangle));
        fill.SetValue(FrameworkElement.WidthProperty, 34.0);
        fill.SetValue(FrameworkElement.HeightProperty, 26.0);
        fill.SetValue(Rectangle.RadiusXProperty, 7.0);
        fill.SetValue(Rectangle.RadiusYProperty, 7.0);
        // Warna gelap tetap terlihat batasnya di jendela gelap, begitu juga sebaliknya.
        fill.SetValue(Shape.StrokeProperty, new SolidColorBrush(Color.FromArgb(0x60, 0x80, 0x80, 0x80)));
        fill.SetValue(Shape.FillProperty, new LinearGradientBrush([.. colors.Select((c, i) => new GradientStop((Color)ColorConverter.ConvertFromString(c), i / (colors.Length - 1.0)))], 35));
        ring.AppendChild(fill);
        var template = new ControlTemplate(typeof(RadioButton)) { VisualTree = ring };
        foreach (var (property, brush) in new[] { (UIElement.IsMouseOverProperty, "ControlStrongStrokeColorDefaultBrush"), (UIElement.IsKeyboardFocusedProperty, "TextFillColorPrimaryBrush"), (System.Windows.Controls.Primitives.ToggleButton.IsCheckedProperty, "AccentFillColorDefaultBrush") })
        {
            var trigger = new Trigger { Property = property, Value = true };
            trigger.Setters.Add(new Setter(Border.BorderBrushProperty, new DynamicResourceExtension(brush), "Ring"));
            template.Triggers.Add(trigger);
        }
        return template;
    }
}
