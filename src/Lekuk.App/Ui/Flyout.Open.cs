using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Threading;
using Lekuk.Platform;

namespace Lekuk.App.Ui;

/// <summary>
/// Panel kecil yang menutup sendiri saat pengguna mengklik di luar. Jendela seperti Dock dan widget biasanya tidak mengambil fokus,
/// jadi selama panelnya terbuka jendela itu dipinjami fokus, lalu dikembalikan.
/// </summary>
public sealed partial class Flyout
{
    private static readonly List<Flyout> Shown = [];
    private readonly Popup _popup;
    private readonly StackPanel _panel = new() { Focusable = true, FocusVisualStyle = null };
    private nint _before;
    private bool _borrowed;
    private IInputElement? _focus;
    private DispatcherTimer? _pinWatch;

    public Flyout(Window owner, double width)
    {
        Owner = owner;
        // Panel ini berdiri sendiri di luar jendelanya, jadi temanya disalin.
        var card = new Border { Child = _panel, Width = width, CornerRadius = new CornerRadius(14), Padding = new Thickness(8), BorderThickness = new Thickness(1), Margin = new Thickness(6) };
        Theme.Inherit(owner.Resources, card.Resources);
        card.Resources["KeyboardMode"] = true;
        KeyboardNavigation.SetDirectionalNavigation(_panel, KeyboardNavigationMode.Cycle);
        KeyboardNavigation.SetTabNavigation(_panel, KeyboardNavigationMode.Cycle);
        card.SetResourceReference(Border.BackgroundProperty, "Panel");
        card.SetResourceReference(Border.BorderBrushProperty, "Track");
        card.SetResourceReference(TextBlock.ForegroundProperty, "Fg");
        card.SetResourceReference(TextBlock.FontFamilyProperty, "TextFont");
        Card = card.Reads();
        _popup = new() { Child = card, PlacementTarget = owner, AllowsTransparency = true, StaysOpen = false, PopupAnimation = PopupAnimation.Fade };
        if (owner is Docking.BarWindow bar) _popup.Opened += (_, _) => KeepAbove(bar.ActiveApp);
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
        _popup.Placement = PlacementMode.MousePoint;
        Open();
    }

    /// <summary>Di atas atau di bawah bagian jendela ini, di tengahnya.</summary>
    public void OpenBeside(Rect area, bool above)
    {
        var slide = new System.Windows.Media.TranslateTransform();
        Card.RenderTransform = slide;
        _popup.Opened += (_, _) => slide.Play(System.Windows.Media.TranslateTransform.YProperty, 0, 210, Motion.Spring, from: above ? 9 : -9);
        _popup.Placement = PlacementMode.Custom;
        _popup.PlacementRectangle = area;
        _popup.CustomPopupPlacementCallback = (size, target, _) =>
        [
            new(new Point((target.Width - size.Width) / 2, above ? -size.Height : target.Height), PopupPrimaryAxis.Horizontal),
        ];
        Open();
    }

    public void Close() => _popup.IsOpen = false;

    /// <summary>Memindahkan fokus ke baris pertama, misalnya setelah isinya diganti.</summary>
    public void FocusFirst() => _panel.Dispatcher.BeginInvoke(() => { if (IsOpen) _panel.MoveFocus(new TraversalRequest(FocusNavigationDirection.First)); }, DispatcherPriority.Input);

    /// <summary>Untuk pemeriksa tampilan: panelnya diserahkan ke sini, tidak dibuka di layar.</summary>
    internal static Action<Flyout>? Passive { get; set; }
    internal Border Detach() { _popup.Child = null; return Card; }

    private void Open()
    {
        if (Passive is not null) { Passive(this); return; }
        On(Owner)?.Close();
        nint hwnd = new WindowInteropHelper(Owner).Handle;
        (_before, _borrowed, _focus) = (OverlayWindow.Foreground(), !OverlayWindow.IsActivatable(hwnd), Keyboard.FocusedElement);
        bool keyboard = InputManager.Current.MostRecentInputDevice is KeyboardDevice;
        if (_borrowed) { OverlayWindow.SetActivatable(hwnd, true); Owner.Activate(); }
        Owner.Deactivated += OnLeave;
        Owner.PreviewKeyDown += OnKey;
        _popup.PreviewKeyDown += OnKey;
        _popup.Closed += (_, _) => Closed?.Invoke();
        Shown.Add(this);
        _popup.IsOpen = true;
        // Popup.Closed baru datang setelah panelnya selesai memudar. Fokus harus kembali saat itu juga: sebelum perintah barisnya berjalan, dan sebelum panel lain dibuka.
        var state = System.ComponentModel.DependencyPropertyDescriptor.FromProperty(Popup.IsOpenProperty, typeof(Popup));
        state.AddValueChanged(_popup, Watch);
        // Dengan mouse belum ada baris yang disorot, tetapi panah langsung bekerja.
        if (keyboard) FocusFirst(); else _panel.Dispatcher.BeginInvoke(() => { if (IsOpen) _panel.Focus(); }, DispatcherPriority.Input);

        void Watch(object? sender, EventArgs e)
        {
            if (_popup.IsOpen) return;
            state.RemoveValueChanged(_popup, Watch);
            HandBack(hwnd);
        }
    }

    private void KeepAbove(nint active)
    {
        // Popup WPF punya HWND sendiri. Menaikkan bar justru ikut menutupi notch.
        if (!IsOpen || PresentationSource.FromVisual(Card) is not HwndSource source) return;
        nint popup = source.Handle;
        if (popup == 0 || popup == new WindowInteropHelper(Owner).Handle) return;
        OverlayWindow.RaisePopup(popup);

        // Aplikasi yang dipin bisa naik lagi tanpa merebut fokus saat menu membuka.
        // Periksa hanya selama menu di atas aplikasi semacam itu masih terbuka.
        if (active == 0 || !AppWindows.IsTopmost(active)) return;
        _pinWatch = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(64) };
        _pinWatch.Tick += (_, _) =>
        {
            if (IsOpen && source.Handle == popup && OverlayWindow.IsAbove(active, popup))
                OverlayWindow.RaisePopup(popup);
        };
        _pinWatch.Start();
    }

    private void HandBack(nint hwnd)
    {
        _pinWatch?.Stop();
        _pinWatch = null;
        Shown.Remove(this);
        Owner.Deactivated -= OnLeave;
        Owner.PreviewKeyDown -= OnKey;
        if (_borrowed)
        {
            OverlayWindow.SetActivatable(hwnd, false);
            if (Owner.IsActive) AppWindows.HandBack(_before);
        }
        else if (Owner.IsActive && _focus is not null) Keyboard.Focus(_focus);
    }

    private void OnLeave(object? sender, EventArgs e) => Close();
    private void OnKey(object sender, KeyEventArgs e) { if (e.Key == Key.Escape) { e.Handled = true; Close(); } }
}
