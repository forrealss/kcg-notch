using System.Windows.Input;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using Raw = Avalonia.Input;

namespace System.Windows.Input
{
    public enum MouseButtonState { Released, Pressed }
    public enum MouseButton { Left, Middle, Right, XButton1, XButton2 }

    public class MouseEventArgs(Raw.PointerEventArgs raw)
    {
        public Raw.PointerEventArgs Raw => raw;
        public bool Handled { get => raw.Handled; set => raw.Handled = value; }
        public object? Source => raw.Source;
        public object? OriginalSource => raw.Source;
        public Point GetPosition(Visual? to) => raw.GetPosition(to);
        public MouseButtonState LeftButton => State(raw.Properties.IsLeftButtonPressed);
        public MouseButtonState RightButton => State(raw.Properties.IsRightButtonPressed);
        public MouseButtonState MiddleButton => State(raw.Properties.IsMiddleButtonPressed);
        internal static MouseButtonState State(bool on) => on ? MouseButtonState.Pressed : MouseButtonState.Released;
    }

    public sealed class MouseButtonEventArgs(Raw.PointerEventArgs raw, object? stage = null) : MouseEventArgs(raw)
    {
        public object? RoutedEvent => stage;
        public int ClickCount => Raw is Raw.PointerPressedEventArgs p ? p.ClickCount : 1;
        public MouseButton ChangedButton => (Raw is Raw.PointerReleasedEventArgs r ? r.InitialPressMouseButton : Pressed()) switch { Avalonia.Input.MouseButton.Right => MouseButton.Right, Avalonia.Input.MouseButton.Middle => MouseButton.Middle, Avalonia.Input.MouseButton.XButton1 => MouseButton.XButton1, Avalonia.Input.MouseButton.XButton2 => MouseButton.XButton2, _ => MouseButton.Left };
        public MouseButtonState ButtonState => State(Raw is Raw.PointerPressedEventArgs);
        private Avalonia.Input.MouseButton Pressed() => Raw.Properties.PointerUpdateKind switch { Avalonia.Input.PointerUpdateKind.RightButtonPressed => Avalonia.Input.MouseButton.Right, Avalonia.Input.PointerUpdateKind.MiddleButtonPressed => Avalonia.Input.MouseButton.Middle, Avalonia.Input.PointerUpdateKind.XButton1Pressed => Avalonia.Input.MouseButton.XButton1, Avalonia.Input.PointerUpdateKind.XButton2Pressed => Avalonia.Input.MouseButton.XButton2, _ => Avalonia.Input.MouseButton.Left };
    }

    /// <summary>Satu gerigi roda bernilai 120, seperti di Windows.</summary>
    public sealed class MouseWheelEventArgs(Raw.PointerWheelEventArgs raw) : MouseEventArgs(raw) { public int Delta => (int)Math.Round((raw.Delta.Y != 0 ? raw.Delta.Y : raw.Delta.X) * 120); }

    public delegate void MouseEventHandler(object sender, MouseEventArgs e);
    public delegate void MouseButtonEventHandler(object sender, MouseButtonEventArgs e);
    public delegate void MouseWheelEventHandler(object sender, MouseWheelEventArgs e);

    public static class Mouse
    {
        internal static Raw.IPointer? Pointer { get; private set; }
        internal static Raw.PointerPressedEventArgs? LastPress { get; private set; }
        private static Raw.PointerEventArgs? _last;
        private static Raw.Cursor? _override;
        internal static bool FromKeyboard { get; private set; }
        public static readonly object PreviewMouseDownEvent = new(), PreviewMouseUpEvent = new(), MouseUpEvent = new();

        static Mouse()
        {
            Raw.InputElement.PointerMovedEvent.AddClassHandler<TopLevel>((_, e) => Remember(e), RoutingStrategies.Tunnel, true);
            Raw.InputElement.PointerPressedEvent.AddClassHandler<TopLevel>((_, e) => { LastPress = e; FromKeyboard = false; Remember(e); InputManager.Current.Raise(new MouseButtonEventArgs(e, PreviewMouseDownEvent)); }, RoutingStrategies.Tunnel, true);
            Raw.InputElement.PointerReleasedEvent.AddClassHandler<TopLevel>((_, e) => Remember(e), RoutingStrategies.Tunnel, true);
            // Diberitahukan sesudah tombol yang diklik menjalankan pekerjaannya.
            Raw.InputElement.PointerReleasedEvent.AddClassHandler<TopLevel>((_, e) => InputManager.Current.Raise(new MouseButtonEventArgs(e, MouseUpEvent)), RoutingStrategies.Bubble, true);
            Raw.InputElement.PointerEnteredEvent.AddClassHandler<TopLevel>((_, e) => Remember(e), RoutingStrategies.Direct, true);
            Raw.InputElement.KeyDownEvent.AddClassHandler<TopLevel>((_, e) => { FromKeyboard = true; Keyboard.Modifiers = e.KeyModifiers; }, RoutingStrategies.Tunnel, true);
            Raw.InputElement.KeyUpEvent.AddClassHandler<TopLevel>((_, e) => Keyboard.Modifiers = e.KeyModifiers, RoutingStrategies.Tunnel, true);
        }

        /// <summary>Memastikan pengamatnya sudah terpasang sebelum jendela pertama muncul.</summary>
        internal static void Watch() { }

        private static void Remember(Raw.PointerEventArgs e)
        {
            (_last, Pointer) = (e, e.Pointer);
            Keyboard.Modifiers = e.KeyModifiers;
        }

        public static MouseButtonState LeftButton => MouseEventArgs.State(_last?.Properties.IsLeftButtonPressed == true);
        public static Point GetPosition(Visual? to)
        {
            // Yang tersimpan bisa sudah lama bila mouse ada di jendela lain, jadi ditanyakan langsung ke layar.
            if (to is not null && TopLevel.GetTopLevel(to) is Window window && Lekuk.Platform.DisplayInfo.Cursor() is var (x, y) && (x, y) != default) return window.TranslatePoint(window.PointToClient(new PixelPoint(x, y)), to) ?? default;
            return _last?.GetPosition(to) ?? default;
        }
        public static Raw.IInputElement? DirectlyOver => _last?.Source as Raw.IInputElement;
        public static Raw.IInputElement? Captured => Pointer?.Captured;

        public static Raw.Cursor? OverrideCursor
        {
            get => _override;
            set { _override = value; foreach (var window in Application.Current?.Windows ?? []) window.Cursor = value; }
        }
    }

    public static class Keyboard
    {
        public static Raw.KeyModifiers Modifiers { get; internal set; }
        public static Raw.IInputElement? FocusedElement => (Application.Current?.Windows ?? []).Where(w => w.IsActive).Concat(Application.Current?.Windows ?? []).Select(w => w.FocusManager?.GetFocusedElement()).FirstOrDefault(f => f is not null);
        public static Raw.IInputElement? Focus(Raw.IInputElement? element) { element?.Focus(Raw.NavigationMethod.Unspecified, Modifiers); return element; }
        public static void ClearFocus() { foreach (var window in Application.Current?.Windows ?? []) window.FocusManager?.Focus(null); }
        public static bool IsKeyDown(Raw.Key key) => key switch
        {
            Raw.Key.LeftShift or Raw.Key.RightShift => Modifiers.HasFlag(Raw.KeyModifiers.Shift),
            Raw.Key.LeftCtrl or Raw.Key.RightCtrl => Modifiers.HasFlag(Raw.KeyModifiers.Control),
            Raw.Key.LeftAlt or Raw.Key.RightAlt => Modifiers.HasFlag(Raw.KeyModifiers.Alt),
            _ => false,
        };
    }

    public abstract class InputDevice;
    public sealed class KeyboardDevice : InputDevice;
    public sealed class MouseDevice : InputDevice;
    public sealed class InputManager
    {
        public static InputManager Current { get; } = new();
        private static readonly InputDevice Keys = new KeyboardDevice(), Pointer = new MouseDevice();
        public event ProcessInputEventHandler? PostProcessInput;
        internal void Raise(MouseButtonEventArgs e) => PostProcessInput?.Invoke(this, new(e));
        public InputDevice MostRecentInputDevice => Mouse.FromKeyboard ? Keys : Pointer;
    }

    public static class Cursors
    {
        public static readonly Raw.Cursor Hand = new(Raw.StandardCursorType.Hand), Arrow = new(Raw.StandardCursorType.Arrow), SizeNS = new(Raw.StandardCursorType.SizeNorthSouth), SizeWE = new(Raw.StandardCursorType.SizeWestEast),
            SizeAll = new(Raw.StandardCursorType.SizeAll), Cross = new(Raw.StandardCursorType.Cross), IBeam = new(Raw.StandardCursorType.Ibeam), Wait = new(Raw.StandardCursorType.Wait), SizeNWSE = new(Raw.StandardCursorType.BottomRightCorner),
            No = new(Raw.StandardCursorType.No), None = new(Raw.StandardCursorType.None);
    }

    public static class KeyInterop
    {
        private static readonly Dictionary<Raw.Key, int> Codes = new()
        {
            [Raw.Key.Back] = 8, [Raw.Key.Tab] = 9, [Raw.Key.Enter] = 13, [Raw.Key.Pause] = 19, [Raw.Key.CapsLock] = 20, [Raw.Key.Escape] = 27, [Raw.Key.Space] = 32, [Raw.Key.PageUp] = 33, [Raw.Key.PageDown] = 34, [Raw.Key.End] = 35, [Raw.Key.Home] = 36,
            [Raw.Key.Left] = 37, [Raw.Key.Up] = 38, [Raw.Key.Right] = 39, [Raw.Key.Down] = 40, [Raw.Key.PrintScreen] = 44, [Raw.Key.Insert] = 45, [Raw.Key.Delete] = 46, [Raw.Key.LWin] = 0x5B, [Raw.Key.RWin] = 0x5C,
            [Raw.Key.Multiply] = 0x6A, [Raw.Key.Add] = 0x6B, [Raw.Key.Subtract] = 0x6D, [Raw.Key.Decimal] = 0x6E, [Raw.Key.Divide] = 0x6F, [Raw.Key.LeftShift] = 0xA0, [Raw.Key.RightShift] = 0xA1, [Raw.Key.LeftCtrl] = 0xA2, [Raw.Key.RightCtrl] = 0xA3,
            [Raw.Key.LeftAlt] = 0xA4, [Raw.Key.RightAlt] = 0xA5, [Raw.Key.OemSemicolon] = 0xBA, [Raw.Key.OemPlus] = 0xBB, [Raw.Key.OemComma] = 0xBC, [Raw.Key.OemMinus] = 0xBD, [Raw.Key.OemPeriod] = 0xBE, [Raw.Key.OemQuestion] = 0xBF,
            [Raw.Key.OemTilde] = 0xC0, [Raw.Key.OemOpenBrackets] = 0xDB, [Raw.Key.OemPipe] = 0xDC, [Raw.Key.OemCloseBrackets] = 0xDD, [Raw.Key.OemQuotes] = 0xDE,
        };

        public static int VirtualKeyFromKey(Raw.Key key) => key switch
        {
            >= Raw.Key.D0 and <= Raw.Key.D9 => 0x30 + (key - Raw.Key.D0),
            >= Raw.Key.A and <= Raw.Key.Z => 0x41 + (key - Raw.Key.A),
            >= Raw.Key.NumPad0 and <= Raw.Key.NumPad9 => 0x60 + (key - Raw.Key.NumPad0),
            >= Raw.Key.F1 and <= Raw.Key.F24 => 0x70 + (key - Raw.Key.F1),
            _ => Codes.GetValueOrDefault(key),
        };
    }

    public enum FocusNavigationDirection { Next, Previous, First, Last, Left, Right, Up, Down }
    public sealed class TraversalRequest(FocusNavigationDirection direction) { public FocusNavigationDirection FocusNavigationDirection => direction; }
    public static class KeyboardNavigation
    {
        public static void SetDirectionalNavigation(Raw.InputElement element, KeyboardNavigationMode mode) { if (mode is KeyboardNavigationMode.Cycle or KeyboardNavigationMode.Contained) Arrows.Enable(element); }
        public static void SetTabIndex(Raw.InputElement element, int index) => element.TabIndex = index;
        public static void SetTabNavigation(Raw.InputElement element, KeyboardNavigationMode mode) => Raw.KeyboardNavigation.SetTabNavigation(element, (Raw.KeyboardNavigationMode)Enum.Parse(typeof(Raw.KeyboardNavigationMode), mode.ToString()));

        /// <summary>Avalonia tidak memindahkan fokus dengan panah di dalam panel biasa, jadi dilakukan di sini.</summary>
        internal static class Arrows
        {
            internal static void Enable(Raw.InputElement element) => element.AddHandler(Raw.InputElement.KeyDownEvent, (_, e) =>
            {
                if (e.Handled || e.Source is TextBox || e.Key is not (Raw.Key.Down or Raw.Key.Up)) return;
                var stops = element.GetVisualDescendants().OfType<Raw.InputElement>().Where(c => c is { Focusable: true, IsEffectivelyVisible: true, IsEffectivelyEnabled: true } && c != element).ToList();
                if (stops.Count == 0) return;
                int at = stops.FindIndex(c => c.IsFocused);
                e.Handled = true;
                stops[(at + (e.Key == Raw.Key.Down ? 1 : at < 0 ? 0 : -1) + stops.Count) % stops.Count].Focus(Raw.NavigationMethod.Directional);
            });
        }
    }
    public enum KeyboardNavigationMode { Continue, Once, Cycle, None, Contained, Local }
}

namespace System.Windows
{
    public static class InputNames
    {
        private static Hook<TOut> Pointer<TOut, TRaw>(Raw.InputElement owner, string name, RoutedEvent<TRaw> what, RoutingStrategies how, Func<TOut, EventHandler<TRaw>> wrap) where TOut : Delegate where TRaw : RoutedEventArgs =>
            new(owner, name, handler =>
            {
                var made = wrap(handler);
                owner.AddHandler(what, made, how);
                return () => owner.RemoveHandler(what, made);
            });

        private static EventHandler<Raw.PointerPressedEventArgs> Down(MouseButtonEventHandler f, Func<Raw.PointerUpdateKind, bool> which) => (s, e) => { if (which(e.Properties.PointerUpdateKind)) f(s!, new(e)); };
        private static EventHandler<Raw.PointerReleasedEventArgs> Up(MouseButtonEventHandler f, Raw.MouseButton? which) => (s, e) => { if (which is null || e.InitialPressMouseButton == which) f(s!, new(e)); };

        extension(Raw.InputElement c)
        {
            public Hook<MouseEventHandler> MouseEnter { get => Pointer<MouseEventHandler, Raw.PointerEventArgs>(c, "enter", Raw.InputElement.PointerEnteredEvent, RoutingStrategies.Direct, f => (s, e) => f(s!, new(e))); set { } }
            public Hook<MouseEventHandler> MouseLeave { get => Pointer<MouseEventHandler, Raw.PointerEventArgs>(c, "leave", Raw.InputElement.PointerExitedEvent, RoutingStrategies.Direct, f => (s, e) => f(s!, new(e))); set { } }
            public Hook<MouseEventHandler> MouseMove { get => Pointer<MouseEventHandler, Raw.PointerEventArgs>(c, "move", Raw.InputElement.PointerMovedEvent, RoutingStrategies.Bubble, f => (s, e) => f(s!, new(e))); set { } }
            public Hook<MouseEventHandler> PreviewMouseMove { get => Pointer<MouseEventHandler, Raw.PointerEventArgs>(c, "premove", Raw.InputElement.PointerMovedEvent, RoutingStrategies.Tunnel, f => (s, e) => f(s!, new(e))); set { } }
            public Hook<MouseButtonEventHandler> MouseLeftButtonDown { get => Pointer<MouseButtonEventHandler, Raw.PointerPressedEventArgs>(c, "ldown", Raw.InputElement.PointerPressedEvent, RoutingStrategies.Bubble, f => Down(f, k => k == Raw.PointerUpdateKind.LeftButtonPressed)); set { } }
            public Hook<MouseButtonEventHandler> PreviewMouseLeftButtonDown { get => Pointer<MouseButtonEventHandler, Raw.PointerPressedEventArgs>(c, "preldown", Raw.InputElement.PointerPressedEvent, RoutingStrategies.Tunnel, f => Down(f, k => k == Raw.PointerUpdateKind.LeftButtonPressed)); set { } }
            public Hook<MouseButtonEventHandler> MouseDown { get => Pointer<MouseButtonEventHandler, Raw.PointerPressedEventArgs>(c, "down", Raw.InputElement.PointerPressedEvent, RoutingStrategies.Bubble, f => Down(f, _ => true)); set { } }
            public Hook<MouseButtonEventHandler> PreviewMouseDown { get => Pointer<MouseButtonEventHandler, Raw.PointerPressedEventArgs>(c, "predown", Raw.InputElement.PointerPressedEvent, RoutingStrategies.Tunnel, f => Down(f, _ => true)); set { } }
            public Hook<MouseButtonEventHandler> MouseRightButtonDown { get => Pointer<MouseButtonEventHandler, Raw.PointerPressedEventArgs>(c, "rdown", Raw.InputElement.PointerPressedEvent, RoutingStrategies.Bubble, f => Down(f, k => k == Raw.PointerUpdateKind.RightButtonPressed)); set { } }
            public Hook<MouseButtonEventHandler> MouseLeftButtonUp { get => Pointer<MouseButtonEventHandler, Raw.PointerReleasedEventArgs>(c, "lup", Raw.InputElement.PointerReleasedEvent, RoutingStrategies.Bubble, f => Up(f, Raw.MouseButton.Left)); set { } }
            public Hook<MouseButtonEventHandler> PreviewMouseLeftButtonUp { get => Pointer<MouseButtonEventHandler, Raw.PointerReleasedEventArgs>(c, "prelup", Raw.InputElement.PointerReleasedEvent, RoutingStrategies.Tunnel, f => Up(f, Raw.MouseButton.Left)); set { } }
            public Hook<MouseButtonEventHandler> MouseRightButtonUp { get => Pointer<MouseButtonEventHandler, Raw.PointerReleasedEventArgs>(c, "rup", Raw.InputElement.PointerReleasedEvent, RoutingStrategies.Bubble, f => Up(f, Raw.MouseButton.Right)); set { } }
            public Hook<MouseButtonEventHandler> MouseUp { get => Pointer<MouseButtonEventHandler, Raw.PointerReleasedEventArgs>(c, "up", Raw.InputElement.PointerReleasedEvent, RoutingStrategies.Bubble, f => Up(f, null)); set { } }
            public Hook<MouseButtonEventHandler> MouseDoubleClick { get => Pointer<MouseButtonEventHandler, Raw.PointerPressedEventArgs>(c, "double", Raw.InputElement.PointerPressedEvent, RoutingStrategies.Bubble, f => (s, e) => { if (e.ClickCount == 2) f(s!, new(e)); }); set { } }
            public Hook<MouseWheelEventHandler> MouseWheel { get => Pointer<MouseWheelEventHandler, Raw.PointerWheelEventArgs>(c, "wheel", Raw.InputElement.PointerWheelChangedEvent, RoutingStrategies.Bubble, f => (s, e) => f(s!, new(e))); set { } }
            public Hook<MouseWheelEventHandler> PreviewMouseWheel { get => Pointer<MouseWheelEventHandler, Raw.PointerWheelEventArgs>(c, "prewheel", Raw.InputElement.PointerWheelChangedEvent, RoutingStrategies.Tunnel, f => (s, e) => f(s!, new(e))); set { } }
            public Hook<EventHandler<Raw.KeyEventArgs>> PreviewKeyDown { get => Pointer<EventHandler<Raw.KeyEventArgs>, Raw.KeyEventArgs>(c, "prekey", Raw.InputElement.KeyDownEvent, RoutingStrategies.Tunnel, f => f); set { } }
            public Hook<EventHandler<Raw.KeyEventArgs>> PreviewKeyUp { get => Pointer<EventHandler<Raw.KeyEventArgs>, Raw.KeyEventArgs>(c, "prekeyup", Raw.InputElement.KeyUpEvent, RoutingStrategies.Tunnel, f => f); set { } }
            public Hook<EventHandler<Raw.TextInputEventArgs>> PreviewTextInput { get => Pointer<EventHandler<Raw.TextInputEventArgs>, Raw.TextInputEventArgs>(c, "pretext", Raw.InputElement.TextInputEvent, RoutingStrategies.Tunnel, f => f); set { } }
            public Hook<EventHandler<RoutedEventArgs>> LostKeyboardFocus { get => new(c, "lostkey", f => { EventHandler<Raw.FocusChangedEventArgs> made = (s, e) => f(s, e); c.AddHandler(Raw.InputElement.LostFocusEvent, made); return () => c.RemoveHandler(Raw.InputElement.LostFocusEvent, made); }); set { } }
            public Hook<EventHandler<RoutedEventArgs>> GotKeyboardFocus { get => new(c, "gotkey", f => { EventHandler<Raw.FocusChangedEventArgs> made = (s, e) => f(s, e); c.AddHandler(Raw.InputElement.GotFocusEvent, made); return () => c.RemoveHandler(Raw.InputElement.GotFocusEvent, made); }); set { } }
            public Hook<EventHandler<LostCapture>> LostMouseCapture { get => new(c, "lostcapture", f => { EventHandler<Raw.PointerCaptureLostEventArgs> made = (s, e) => f(s, new(e.Source)); c.AddHandler(Raw.InputElement.PointerCaptureLostEvent, made); return () => c.RemoveHandler(Raw.InputElement.PointerCaptureLostEvent, made); }); set { } }

            public bool IsMouseOver => c.IsPointerOver;
            public bool IsMouseCaptured => ReferenceEquals(Mouse.Captured, c);
            public bool IsKeyboardFocused => c.IsFocused;
            public bool CaptureMouse() { if (Mouse.Pointer is not { } p) return false; p.Capture(c); return ReferenceEquals(p.Captured, c); }
            public void ReleaseMouseCapture() { if (ReferenceEquals(Mouse.Captured, c)) Mouse.Pointer?.Capture(null); }
            public bool MoveFocus(TraversalRequest request)
            {
                var stops = c.GetVisualDescendants().OfType<Raw.InputElement>().Where(d => d is { Focusable: true, IsEffectivelyVisible: true, IsEffectivelyEnabled: true }).ToList();
                return (request.FocusNavigationDirection == FocusNavigationDirection.Last ? stops.LastOrDefault() : stops.FirstOrDefault())?.Focus(Raw.NavigationMethod.Directional) == true;
            }
        }
    }

    public sealed class LostCapture(object? source) { public object? OriginalSource => source; }
}
