using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace Lekuk.App.Ui;

/// <summary>Beri label ruang untuk dibaca. Editor yang lebar pindah ke bawah pada jendela sempit.</summary>
internal sealed class SettingsPair : Panel
{
    private const double Gap = 18;
    private bool _stack;

    public SettingsPair(UIElement label, UIElement editor)
    {
        Children.Add(label);
        Children.Add(editor);
        MinHeight = 48;
    }

    public UIElement Editor => Children[1];

    protected override Size MeasureOverride(Size available)
    {
        var label = Children[0];
        var editor = Editor;
        editor.Measure(new Size(available.Width, double.PositiveInfinity));
        var size = editor.DesiredSize;
        _stack = size.Width > available.Width - 155 && size.Width > available.Width * 0.55;
        double width = _stack ? available.Width : Math.Max(0, available.Width - size.Width - Gap);
        label.Measure(new Size(width, double.PositiveInfinity));
        double height = _stack ? label.DesiredSize.Height + 7 + size.Height + 20 : Math.Max(label.DesiredSize.Height + 18, size.Height + 14);
        return new Size(double.IsFinite(available.Width) ? available.Width : label.DesiredSize.Width + size.Width + Gap, height);
    }

    protected override Size ArrangeOverride(Size final)
    {
        var label = Children[0];
        var size = Editor.DesiredSize;
        label.Arrange(new Rect(0, _stack ? 9 : (final.Height - label.DesiredSize.Height) / 2,
            _stack ? final.Width : Math.Max(0, final.Width - size.Width - Gap), label.DesiredSize.Height));
        Editor.Arrange(new Rect(_stack ? 0 : Math.Max(0, final.Width - size.Width),
            _stack ? 16 + label.DesiredSize.Height : (final.Height - size.Height) / 2, size.Width, size.Height));
        return final;
    }
}
