using System.Windows.Controls;
using System.Windows.Input;

namespace Lekuk.App.Ui;

/// <summary>Tombol tanpa bingkai yang kliknya diurus jendelanya. Bila tombol seperti ini sempat menangkap mouse, semua klik berikutnya jatuh kepadanya.</summary>
public abstract class BareButton : Button
{
    protected BareButton()
    {
        OverridesDefaultStyle = true;
        Template = new ControlTemplate(typeof(BareButton)) { VisualTree = new System.Windows.FrameworkElementFactory(typeof(ContentPresenter)) };
    }

    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e) { }
}
