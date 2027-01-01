using System.Windows;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Templates;

namespace Lekuk.App.Ui;

/// <summary>Tombol tanpa bingkai yang kliknya diurus jendelanya.</summary>
public abstract class BareButton : Button
{
    protected BareButton() => Template = new FuncControlTemplate<BareButton>((b, _) => new ContentPresenter { Name = "PART_ContentPresenter", [!ContentPresenter.ContentProperty] = b[!ContentProperty] });
    protected override Type StyleKeyOverride => typeof(BareButton);
    protected override void OnPointerPressed(Avalonia.Input.PointerPressedEventArgs e) { }
    protected override void OnPointerReleased(Avalonia.Input.PointerReleasedEventArgs e) { }
}
