using System.Windows;
using System.Windows.Input;
using System.Windows.Media.Animation;
using Avalonia.Controls.Metadata;

namespace Lekuk.App.Ui;

/// <summary>Sakelar dengan ambang seret. Klik, spasi, dan otomasi tetap lewat CheckBox. Tampilannya ada di Gaya.axaml.</summary>
public sealed class SettingsSwitch : CheckBox
{
    private const double Travel = 20;
    private readonly TranslateTransform _position = new();
    private readonly ScaleTransform _scale = new();
    private Border? _light;
    private double? _down;
    private bool _dragging;

    protected override Type StyleKeyOverride => typeof(SettingsSwitch);

    protected override void OnApplyTemplate(TemplateAppliedEventArgs e)
    {
        base.OnApplyTemplate(e);
        _light = e.NameScope.Find<Border>("Light");
        if (e.NameScope.Find<Border>("Ball") is { } ball) ball.RenderTransform = new TransformGroup { Children = { _scale, _position } };
        Settle(false);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == IsCheckedProperty) Settle(IsLoaded);
    }

    protected override void OnPointerPressed(Avalonia.Input.PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        if (!IsPressed) return;
        _down = e.GetPosition(this).X;
        Motion.Press(_scale, 1.13, 0.94);
    }

    protected override void OnPointerMoved(Avalonia.Input.PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        if (_down is not double start) return;
        double dx = e.GetPosition(this).X - start;
        if (!_dragging && Math.Abs(dx) < SystemParameters.MinimumHorizontalDragDistance) return;
        _dragging = true;
        MoveTo(Math.Clamp((IsChecked == true ? Travel : 0) + dx, 0, Travel), false);
    }

    protected override void OnPointerReleased(Avalonia.Input.PointerReleasedEventArgs e)
    {
        bool dragged = _dragging, next = _position.X >= Travel / 2;
        (_down, _dragging) = (null, false);
        if (!dragged) { base.OnPointerReleased(e); if (IsLoaded) Settle(true); return; }
        e.Handled = true;
        e.Pointer.Capture(null);
        if (next != IsChecked) OnClick(); else Settle(IsLoaded);
    }

    protected override void OnPointerCaptureLost(Avalonia.Input.PointerCaptureLostEventArgs e)
    {
        base.OnPointerCaptureLost(e);
        (_down, _dragging) = (null, false);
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
