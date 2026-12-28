using System.Windows;
using System.Windows.Input;
using Avalonia.Controls.Primitives.PopupPositioning;
using Lekuk.Platform;

namespace Lekuk.App.Ui;

/// <summary>Panel kecil yang menutup sendiri saat pengguna mengklik di luar.</summary>
public sealed partial class Flyout
{
    private static readonly List<Flyout> Shown = [];
    private readonly Popup _popup;
    private readonly StackPanel _panel = new() { Focusable = true };
    private nint _before;
    private bool _borrowed;
    private IInputElement? _focus;

    public Flyout(Window owner, double width)
    {
        Owner = owner;
        var card = new Border { Child = _panel, Width = width, CornerRadius = new CornerRadius(14), Padding = new Thickness(8), BorderThickness = new Thickness(1), Margin = new Thickness(6) };
        Theme.Inherit(owner.Resources, card.Resources);
        card.Resources["KeyboardMode"] = true;
        System.Windows.Input.KeyboardNavigation.SetDirectionalNavigation(_panel, System.Windows.Input.KeyboardNavigationMode.Cycle);
        card.SetResourceReference(Border.BackgroundProperty, "Panel");
        card.SetResourceReference(Border.BorderBrushProperty, "Track");
        card.SetResourceReference(TextBlock.ForegroundProperty, "Fg");
        card.SetResourceReference(TextBlock.FontFamilyProperty, "TextFont");
        Card = card.Reads();
        _popup = new() { Child = card, PlacementTarget = owner, IsLightDismissEnabled = true, Topmost = true };
        ((ISetLogicalParent)_popup).SetParent(owner);
    }

    public Window Owner { get; }
    public Border Card { get; }
    public UIElementCollection Items => _panel.Children;
    public bool IsOpen => _popup.IsOpen;
    public event Action? Closed;

    /// <summary>Panel yang sedang terbuka milik jendela ini.</summary>
    public static Flyout? On(Window owner) => Shown.Find(f => f.Owner == owner);

    public void OpenAtMouse()
    {
        _popup.Placement = PlacementMode.Pointer;
        Open();
    }

    /// <summary>Di atas atau di bawah bagian jendela ini, di tengahnya.</summary>
    public void OpenBeside(Rect area, bool above)
    {
        var slide = new TranslateTransform();
        Card.RenderTransform = slide;
        _popup.Opened += (_, _) => slide.Play(TranslateTransform.YProperty, 0, 210, Motion.Spring, from: above ? 9 : -9);
        (_popup.Placement, _popup.PlacementRect) = (PlacementMode.AnchorAndGravity, area);
        (_popup.PlacementAnchor, _popup.PlacementGravity) = above ? (PopupAnchor.Top, PopupGravity.Top) : (PopupAnchor.Bottom, PopupGravity.Bottom);
        Open();
    }

    public void Close() => _popup.IsOpen = false;

    /// <summary>Memindahkan fokus ke baris pertama, misalnya setelah isinya diganti.</summary>
    public void FocusFirst() => Dispatcher.UIThread.Post(() => { if (IsOpen) _panel.MoveFocus(new TraversalRequest(FocusNavigationDirection.First)); }, DispatcherPriority.Input);

    /// <summary>Untuk pemeriksa tampilan: panelnya diserahkan ke sini, tidak dibuka di layar.</summary>
    internal static Action<Flyout>? Passive { get; set; }
    internal Border Detach() { _popup.Child = null; return Card; }

    private void Open()
    {
        if (Passive is not null) { Passive(this); return; }
        On(Owner)?.Close();
        (_before, _borrowed, _focus) = (OverlayWindow.Foreground(), !OverlayWindow.IsActivatable(Owner.Id), Keyboard.FocusedElement);
        bool keyboard = InputManager.Current.MostRecentInputDevice is KeyboardDevice;
        if (_borrowed) { OverlayWindow.SetActivatable(Owner.Id, true); Owner.Activate(); }
        _popup.AddHandler(Avalonia.Input.InputElement.KeyDownEvent, OnKey, Avalonia.Interactivity.RoutingStrategies.Tunnel);
        Owner.AddHandler(Avalonia.Input.InputElement.KeyDownEvent, OnKey, Avalonia.Interactivity.RoutingStrategies.Tunnel);
        _popup.Closed += OnClosed;
        Shown.Add(this);
        _popup.IsOpen = true;
        if (keyboard) FocusFirst(); else Dispatcher.UIThread.Post(() => { if (IsOpen) _panel.Focus(); }, DispatcherPriority.Input);
    }

    private void OnClosed(object? sender, EventArgs e)
    {
        _popup.Closed -= OnClosed;
        Owner.RemoveHandler(Avalonia.Input.InputElement.KeyDownEvent, OnKey);
        Shown.Remove(this);
        ((ISetLogicalParent)_popup).SetParent(null);
        if (_borrowed)
        {
            OverlayWindow.SetActivatable(Owner.Id, false);
            if (Owner.IsActive) AppWindows.HandBack(_before);
        }
        else if (Owner.IsActive && _focus is not null) Keyboard.Focus(_focus);
        Closed?.Invoke();
    }

    private void OnKey(object? sender, KeyEventArgs e) { if (e.Key == Key.Escape) { e.Handled = true; Close(); } }
}
