using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;

namespace Lekuk.App.Ui;

public static partial class Direction
{
    /// <summary>Untuk isi milik pengguna, misalnya judul lagu atau catatan: dibaca menurut hurufnya sendiri, tetapi tetap menempel di sisi awal tampilan.</summary>
    public static readonly DependencyProperty OwnProperty = DependencyProperty.RegisterAttached("Own", typeof(bool), typeof(Direction),
        new PropertyMetadata(false, (d, e) => { if (e.NewValue is true && d is FrameworkElement element) element.Own(); }));
    public static bool GetOwn(DependencyObject element) => (bool)element.GetValue(OwnProperty);
    public static void SetOwn(DependencyObject element, bool value) => element.SetValue(OwnProperty, value);

    /// <inheritdoc cref="OwnProperty"/>
    public static T Own<T>(this T element) where T : FrameworkElement
    {
        element.SetValue(StartsProperty, element.GetValue(AlignmentOf(element)) is TextAlignment.Left);
        // Arahnya tidak diikat langsung: WPF membuang ikatan pada FlowDirection saat elemennya dipasang ke jendela yang arahnya berbeda.
        element.SetBinding(ContentProperty, new Binding { Source = element, Path = new PropertyPath(element is TextBox ? TextBox.TextProperty : TextBlock.TextProperty), Mode = BindingMode.OneWay });
        return element;
    }

    private static readonly DependencyProperty ContentProperty = DependencyProperty.RegisterAttached("Content", typeof(string), typeof(Direction), new PropertyMetadata(null, (d, e) => Follow((FrameworkElement)d, (string?)e.NewValue)));
    private static readonly DependencyProperty StartsProperty = DependencyProperty.RegisterAttached("Starts", typeof(bool), typeof(Direction), new PropertyMetadata(false));
    private static readonly DependencyProperty TurnedProperty = DependencyProperty.RegisterAttached("Turned", typeof(bool), typeof(Direction), new PropertyMetadata(false));

    private static DependencyProperty AlignmentOf(FrameworkElement element) => element is TextBox ? TextBox.TextAlignmentProperty : TextBlock.TextAlignmentProperty;

    private static void Follow(FrameworkElement element, string? content)
    {
        var direction = Of(content);
        bool turned = direction != Reading;
        element.FlowDirection = direction;
        if ((bool)element.GetValue(StartsProperty)) element.SetValue(AlignmentOf(element), turned ? TextAlignment.Right : TextAlignment.Left);
        if ((bool)element.GetValue(TurnedProperty) == turned) return;
        element.SetValue(TurnedProperty, turned);
        // Tempat untuk tombol di ujung kolom ketik tetap di sisi yang sama.
        if (element is TextBox { Padding: var p } box && p.Left != p.Right) box.Padding = new Thickness(p.Right, p.Top, p.Left, p.Bottom);
    }
}
