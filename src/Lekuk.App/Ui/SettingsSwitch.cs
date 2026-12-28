using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace Lekuk.App.Ui;

/// <summary>Sakelar dengan ambang seret. Klik, spasi, dan otomasi tetap lewat CheckBox.</summary>
public sealed class SettingsSwitch : CheckBox
{
    private const double Travel = 20;
    private readonly TranslateTransform _position = new();
    private readonly ScaleTransform _scale = new();
    private Border? _light;
    private double? _down;
    private bool _dragging;

    public override void OnApplyTemplate()
    {
        base.OnApplyTemplate();
        _light = GetTemplateChild("Light") as Border;
        if (GetTemplateChild("Ball") is Border ball)
            ball.RenderTransform = new TransformGroup { Children = { _scale, _position } };
        Settle(false);
    }

    protected override void OnChecked(RoutedEventArgs e) { Settle(IsLoaded); base.OnChecked(e); }
    protected override void OnUnchecked(RoutedEventArgs e) { Settle(IsLoaded); base.OnUnchecked(e); }

    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonDown(e);
        if (!IsMouseCaptured) return;
        _down = e.GetPosition(this).X;
        Motion.Press(_scale, 1.13, 0.94);
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (_down is not double start || !IsMouseCaptured || e.LeftButton != MouseButtonState.Pressed) return;
        double dx = e.GetPosition(this).X - start;
        if (!_dragging && Math.Abs(dx) < SystemParameters.MinimumHorizontalDragDistance) return;
        _dragging = true;
        double x = Math.Clamp((IsChecked == true ? Travel : 0) + dx, 0, Travel);
        MoveTo(x, false);
    }

    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        if (!_dragging) { base.OnMouseLeftButtonUp(e); return; }
        bool next = _position.X >= Travel / 2;
        e.Handled = true;
        ReleaseMouseCapture();
        if (next != IsChecked) OnClick();
    }

    protected override void OnLostMouseCapture(MouseEventArgs e)
    {
        base.OnLostMouseCapture(e);
        _down = null;
        _dragging = false;
        Settle(IsLoaded);
    }

    private void Settle(bool animate)
    {
        MoveTo(IsChecked == true ? Travel : 0, animate);
        if (animate) Motion.Release(_scale);
    }

    private void MoveTo(double x, bool animate)
    {
        if (_light is null) return;
        if (animate && Motion.IsOn)
        {
            _position.Play(TranslateTransform.XProperty, x, 300, Motion.Spring);
            _light.Play(OpacityProperty, x / Travel, 145);
        }
        else
        {
            _position.BeginAnimation(TranslateTransform.XProperty, null);
            _light.BeginAnimation(OpacityProperty, null);
            _position.X = x;
            _light.Opacity = x / Travel;
        }
    }
}
