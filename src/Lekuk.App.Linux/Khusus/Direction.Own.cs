using Avalonia.Controls;
using Avalonia.Reactive;
using System.Windows;

namespace Lekuk.App.Ui;

public static partial class Direction
{
    /// <summary>Untuk isi milik pengguna, misalnya judul lagu atau catatan: dibaca menurut hurufnya sendiri, tetapi tetap menempel di sisi awal tampilan.</summary>
    public static readonly AttachedProperty<bool> OwnProperty = AvaloniaProperty.RegisterAttached<Control, bool>("Own", typeof(Direction));
    public static bool GetOwn(AvaloniaObject element) => element.GetValue(OwnProperty);
    public static void SetOwn(AvaloniaObject element, bool value) => element.SetValue(OwnProperty, value);

    static Direction() => OwnProperty.Changed.Subscribe(new AnonymousObserver<AvaloniaPropertyChangedEventArgs<bool>>(e => { if (e.NewValue.Value && e.Sender is Avalonia.Controls.Control c) c.Own(); }));

    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Avalonia.Controls.Control, object> Followed = [];

    /// <inheritdoc cref="OwnProperty"/>
    public static T Own<T>(this T element) where T : Avalonia.Controls.Control
    {
        if (!Followed.TryAdd(element, element)) return element;
        // TextAlignment "Start" di Avalonia sudah mengikuti arah bacanya, jadi cukup arahnya yang diatur.
        element.PropertyChanged += (_, e) => { if (e.Property == TextBlock.TextProperty || e.Property == Avalonia.Controls.TextBox.TextProperty) Follow(element, e.NewValue as string); };
        Follow(element, element switch { Avalonia.Controls.TextBox box => box.Text, TextBlock text => text.Text, _ => null });
        return element;
    }

    private static void Follow(Avalonia.Controls.Control element, string? content)
    {
        var direction = Of(content);
        bool turned = direction != Reading;
        bool before = element.FlowDirection != Reading && element.IsSet(Visual.FlowDirectionProperty);
        element.FlowDirection = direction;
        if (element is TextBlock { TextAlignment: TextAlignment.Left or TextAlignment.Right } text) text.TextAlignment = turned ? TextAlignment.Right : TextAlignment.Left;
        // Tempat untuk tombol di ujung kolom ketik tetap di sisi yang sama.
        if (element is Avalonia.Controls.TextBox { Padding: var p } box && p.Left != p.Right && turned != before) box.Padding = new Thickness(p.Right, p.Top, p.Left, p.Bottom);
    }
}
