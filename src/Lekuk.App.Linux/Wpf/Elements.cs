using System.Windows.Data;
using System.Windows.Media.Animation;
using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Interactivity;
using Avalonia.LogicalTree;
using Avalonia.Reactive;
using Avalonia.VisualTree;
using Media = System.Windows.Media;

namespace System.Windows
{
    public enum LineStackingStrategy { BlockLineHeight, MaxHeight }

    public sealed class ThemeMode
    {
        public static readonly ThemeMode System = new(null), Light = new(Avalonia.Styling.ThemeVariant.Light), Dark = new(Avalonia.Styling.ThemeVariant.Dark);
        internal Avalonia.Styling.ThemeVariant? Variant { get; }
        private ThemeMode(Avalonia.Styling.ThemeVariant? variant) => Variant = variant;
    }

    public enum Visibility { Visible, Hidden, Collapsed }

    [Flags] public enum FrameworkPropertyMetadataOptions { None = 0, AffectsMeasure = 1, AffectsArrange = 2, AffectsRender = 16, Inherits = 32 }

    public readonly struct DependencyPropertyChangedEventArgs(AvaloniaProperty property, object? before, object? after)
    {
        public AvaloniaProperty Property => property;
        public object? OldValue => before;
        public object? NewValue => after;
    }
    public delegate void PropertyChangedCallback(AvaloniaObject d, DependencyPropertyChangedEventArgs e);

    public class PropertyMetadata(object? initial = null, PropertyChangedCallback? changed = null)
    {
        public object? DefaultValue => initial;
        public PropertyChangedCallback? Changed => changed;
    }

    public sealed class FrameworkPropertyMetadata(object? initial, FrameworkPropertyMetadataOptions options, PropertyChangedCallback? changed = null) : PropertyMetadata(initial, changed)
    {
        public FrameworkPropertyMetadata() : this(null, FrameworkPropertyMetadataOptions.None) { }
        public FrameworkPropertyMetadata(object? initial) : this(initial, FrameworkPropertyMetadataOptions.None) { }
        public bool AffectsRender { get; set; } = options.HasFlag(FrameworkPropertyMetadataOptions.AffectsRender);
        public bool AffectsMeasure { get; set; } = options.HasFlag(FrameworkPropertyMetadataOptions.AffectsMeasure);
        public bool Inherits { get; set; } = options.HasFlag(FrameworkPropertyMetadataOptions.Inherits);
    }

    public readonly record struct DpiScale(double DpiScaleX, double DpiScaleY) { public double PixelsPerDip => DpiScaleY; }
    public readonly record struct SizeChangedInfo(Size PreviousSize, Size NewSize) { public bool WidthChanged => PreviousSize.Width != NewSize.Width; public bool HeightChanged => PreviousSize.Height != NewSize.Height; }

    public static class ElementNames
    {
        // Avalonia menyimpan properti menurut jenis isinya, sedangkan WPF mendaftarkannya dengan Type biasa.
        internal static AvaloniaProperty Make(string name, Type type, Type owner, PropertyMetadata? meta, bool attached)
        {
            object? initial = meta?.DefaultValue ?? (type.IsValueType ? Activator.CreateInstance(type) : null);
            var made = (AvaloniaProperty)typeof(ElementNames).GetMethod(nameof(Register), Reflection.BindingFlags.NonPublic | Reflection.BindingFlags.Static)!.MakeGenericMethod(type).Invoke(null, [name, owner, initial, attached, (meta as FrameworkPropertyMetadata)?.Inherits == true])!;
            if (meta is not null) Follow(made, owner, meta, attached);
            return made;
        }

        private static AvaloniaProperty Register<T>(string name, Type owner, object? initial, bool attached, bool inherits) => 
#pragma warning disable AVP1001 // dipanggil dari penginisialisasi statis pemiliknya
            AvaloniaProperty.RegisterAttached<AvaloniaObject, T>(name, owner, (T)initial!, inherits);
#pragma warning restore AVP1001

        private static void Follow(AvaloniaProperty property, Type owner, PropertyMetadata meta, bool attached)
        {
            var frame = meta as FrameworkPropertyMetadata;
            if (meta.Changed is null && frame is not { AffectsRender: true } and not { AffectsMeasure: true }) return;
            property.Changed.Subscribe(new AnonymousObserver<AvaloniaPropertyChangedEventArgs>(e =>
            {
                if (!attached && !owner.IsInstanceOfType(e.Sender)) return;
                if (frame?.AffectsMeasure == true) (e.Sender as Avalonia.Layout.Layoutable)?.InvalidateMeasure();
                if (frame?.AffectsRender == true) (e.Sender as Visual)?.InvalidateVisual();
                meta.Changed?.Invoke(e.Sender, new(property, e.OldValue, e.NewValue));
            }));
        }

        private static AvaloniaProperty Adopt<TOwner, T>(StyledProperty<T> property) where TOwner : AvaloniaObject =>
#pragma warning disable AVP1001
            property.AddOwner<TOwner>();
#pragma warning restore AVP1001

        extension(AvaloniaProperty)
        {
            public static AvaloniaProperty Register(string name, Type type, Type owner, PropertyMetadata? meta = null) => Make(name, type, owner, meta, false);
            public static AvaloniaProperty RegisterAttached(string name, Type type, Type owner, PropertyMetadata? meta = null) => Make(name, type, owner, meta, true);
        }

        extension(AvaloniaProperty property)
        {
            public AvaloniaProperty AddOwner(Type owner, PropertyMetadata? meta = null)
            {
                var made = (AvaloniaProperty)typeof(ElementNames).GetMethod(nameof(Adopt), Reflection.BindingFlags.NonPublic | Reflection.BindingFlags.Static)!.MakeGenericMethod(owner, property.PropertyType).Invoke(null, [property])!;
                if (meta is not null) Follow(made, owner, meta, false);
                return made;
            }
        }

        extension(AvaloniaObject target)
        {
            public void BeginAnimation(AvaloniaProperty property, AnimationTimeline? move) => System.Windows.Media.Animation.Clock.Begin(target, property, move);
        }

        internal static Hook<Action<object, DependencyPropertyChangedEventArgs>> Shown(Avalonia.Controls.Control c) => new(c, "visible", f =>
        {
            EventHandler<AvaloniaPropertyChangedEventArgs> made = (s, e) => { if (e.Property == Visual.IsVisibleProperty) f(s!, new(e.Property, e.OldValue, e.NewValue)); };
            c.PropertyChanged += made;
            return () => c.PropertyChanged -= made;
        });

        /// <summary>Elemen yang belum dipasang di jendela mana pun tetap mendapat sumber daya aplikasinya, seperti di WPF.</summary>
        internal static object? Find(IResourceHost from, object key)
        {
            var theme = (from as StyledElement)?.ActualThemeVariant;
            return ResourceNodeExtensions.TryFindResource(from, key, theme, out object? found) || Application.Current is { } app && app.TryGetResource(key, theme, out found) ? found : null;
        }

        extension(StyledElement e)
        {
            /// <summary>Nilai yang mengikuti sumber daya bernama ini, termasuk saat temanya berganti.</summary>
            public void SetResourceReference(AvaloniaProperty property, object key) => e.Bind(property, new Avalonia.Markup.Xaml.MarkupExtensions.DynamicResourceExtension(key));
            public Avalonia.Styling.ControlTheme? Style { get => e.Theme; set => e.Theme = value; }
            public object? TryFindResource(object key) => Find(e, key);
            public object FindResource(object key) => Find(e, key) ?? throw new KeyNotFoundException(key.ToString());
            public object? DataSource => e.DataContext;
        }

        extension(Avalonia.Application app)
        {
            public object? TryFindResource(object key) => Find(app, key);
            public object FindResource(object key) => Find(app, key) ?? throw new KeyNotFoundException(key.ToString());
        }

        extension(StyledElement) { public static AvaloniaProperty StyleProperty => StyledElement.ThemeProperty; }

        private static readonly AttachedProperty<object?> FocusStyle = AvaloniaProperty.RegisterAttached<Avalonia.Controls.Control, object?>("FocusVisualStyle", typeof(ElementNames));

        extension(Avalonia.Controls.Control)
        {
            public static AvaloniaProperty VisibilityProperty => Visual.IsVisibleProperty;
            public static AvaloniaProperty CursorProperty => Avalonia.Input.InputElement.CursorProperty;
            public static AvaloniaProperty OpacityProperty => Visual.OpacityProperty;
            public static AvaloniaProperty FocusVisualStyleProperty => FocusStyle;
        }

        extension(Avalonia.Controls.Control c)
        {
            public Visibility Visibility { get => c.IsVisible ? Visibility.Visible : Visibility.Collapsed; set => c.IsVisible = value == Visibility.Visible; }
            public object? ToolTip { get => Avalonia.Controls.ToolTip.GetTip(c); set => Avalonia.Controls.ToolTip.SetTip(c, value); }
            public double ActualWidth => c.Bounds.Width;
            public double ActualHeight => c.Bounds.Height;
            public Size RenderSize => c.Bounds.Size;
            public Thickness LayoutMargin => c.Margin;
            public object? FocusVisualStyle { set { if (value is null) c.FocusAdorner = null; } }
            public Hook<Action<object, DependencyPropertyChangedEventArgs>> IsVisibleChanged
            {
                get => Shown(c);
                set { }
            }
            public Hook<Action<object, DependencyPropertyChangedEventArgs>> IsKeyboardFocusWithinChanged
            {
                get => new(c, "within", f =>
                {
                    EventHandler<AvaloniaPropertyChangedEventArgs> made = (s, e) => { if (e.Property == Avalonia.Input.InputElement.IsKeyboardFocusWithinProperty) f(s!, new(e.Property, e.OldValue, e.NewValue)); };
                    c.PropertyChanged += made;
                    return () => c.PropertyChanged -= made;
                });
                set { }
            }
            public void SetBinding(AvaloniaProperty property, Data.Binding binding) => binding.Attach(c, property);
            public void BringIntoViewLater() => Dispatcher.UIThread.Post(c.BringIntoView, DispatcherPriority.Loaded);
            public bool AllowDrop { get => Avalonia.Input.DragDrop.GetAllowDrop(c); set => Avalonia.Input.DragDrop.SetAllowDrop(c, value); }
            public Hook<EventHandler<DragEventArgs>> DragEnter { get => Drags(c, "denter", Avalonia.Input.DragDrop.DragEnterEvent); set { } }
            public Hook<EventHandler<DragEventArgs>> DragOver { get => Drags(c, "dover", Avalonia.Input.DragDrop.DragOverEvent); set { } }
            public Hook<EventHandler<DragEventArgs>> DragLeave { get => Drags(c, "dleave", Avalonia.Input.DragDrop.DragLeaveEvent); set { } }
            public Hook<EventHandler<DragEventArgs>> Drop { get => Drags(c, "drop", Avalonia.Input.DragDrop.DropEvent); set { } }
            public Hook<EventHandler<DragEventArgs>> PreviewDragOver { get => Drags(c, "pdover", Avalonia.Input.DragDrop.DragOverEvent); set { } }
        }


        private static Hook<EventHandler<DragEventArgs>> Drags(Avalonia.Controls.Control c, string name, RoutedEvent<Avalonia.Input.DragEventArgs> what) => new(c, name, f =>
        {
            EventHandler<Avalonia.Input.DragEventArgs> made = (s, e) => f(s, new(e));
            c.AddHandler(what, made);
            return () => c.RemoveHandler(what, made);
        });

        extension(Avalonia.Controls.Primitives.ToggleButton box)
        {
            public Hook<EventHandler<RoutedEventArgs>> Checked { get => Toggled(box, "on", true); set { } }
            public Hook<EventHandler<RoutedEventArgs>> Unchecked { get => Toggled(box, "off", false); set { } }
        }

        private static Hook<EventHandler<RoutedEventArgs>> Toggled(Avalonia.Controls.Primitives.ToggleButton box, string name, bool on) => new(box, name, f =>
        {
            // Dari perubahan nilainya langsung, supaya urutannya sama dengan WPF.
            EventHandler<AvaloniaPropertyChangedEventArgs> made = (s, e) => { if (e.Property == Avalonia.Controls.Primitives.ToggleButton.IsCheckedProperty && e.NewValue as bool? == on) f(s, new RoutedEventArgs(null, s)); };
            box.PropertyChanged += made;
            return () => box.PropertyChanged -= made;
        });

        extension(Grid) { public static AvaloniaProperty ZIndexProperty => Visual.ZIndexProperty; }
        extension(Panel) { public static void SetZIndex(Avalonia.Controls.Control c, int z) => c.ZIndex = z; public static int GetZIndex(Avalonia.Controls.Control c) => c.ZIndex; }

        extension(ScrollViewer view)
        {
            public double VerticalOffset => view.Offset.Y;
            public double HorizontalOffset => view.Offset.X;
            public double ViewportHeight => view.Viewport.Height;
            public double ViewportWidth => view.Viewport.Width;
            public double ExtentHeight => view.Extent.Height;
            public double ExtentWidth => view.Extent.Width;
            public double ScrollableHeight => Math.Max(0, view.Extent.Height - view.Viewport.Height);
            public double ScrollableWidth => Math.Max(0, view.Extent.Width - view.Viewport.Width);
            public void ScrollToVerticalOffset(double y) => view.Offset = new(view.Offset.X, Math.Clamp(y, 0, view.ScrollableHeight));
            public void ScrollToHorizontalOffset(double x) => view.Offset = new(Math.Clamp(x, 0, view.ScrollableWidth), view.Offset.Y);
            public void ScrollToTop() => view.ScrollToHome();
            public void ScrollToBottom() => view.ScrollToEnd();
            public bool CanContentScroll { set { } }
        }

        extension(TextBlock text)
        {
            public LineStackingStrategy LineStackingStrategy { get => LineStackingStrategy.BlockLineHeight; set { } }
            public Documents.Typography Typography => new(text);
        }

        extension(Slider slider) { public bool IsMouseCaptureWithin => Input.Mouse.Captured is Visual v && (v == slider || slider.IsVisualAncestorOf(v)); }
        extension(ScrollChangedEventArgs e) { public double ExtentHeightChange => e.ExtentDelta.Y; public double ViewportHeightChange => e.ViewportDelta.Y; }
        extension(Avalonia.Input.KeyEventArgs e) { public Avalonia.Input.Key SystemKey => e.Key; }
        extension(RoutedEventArgs e) { public object? OriginalSource => e.Source; }

        extension(ResourceDictionary r) { public bool Contains(object key) => r.ContainsKey(key); }

        extension(Border b) { public static AvaloniaProperty BackgroundBrushProperty => Border.BackgroundProperty; }
        extension(Avalonia.Automation.Peers.ControlAutomationPeer) { }

        extension(DispatcherTimer t) { public Dispatcher Dispatcher => Dispatcher.UIThread; }
    }

    public static class VisualTreeHelper
    {
        public static AvaloniaObject? GetParent(AvaloniaObject child) => (child as Visual)?.GetVisualParent();
        public static int GetChildrenCount(AvaloniaObject parent) => (parent as Visual)?.GetVisualChildren().Count() ?? 0;
        public static AvaloniaObject GetChild(AvaloniaObject parent, int index) => ((Visual)parent).GetVisualChildren().ElementAt(index);
        public static DpiScale GetDpi(Visual visual) { double s = TopLevel.GetTopLevel(visual)?.RenderScaling ?? 1; return new(s, s); }
    }

    public static class LogicalTreeHelper
    {
        public static AvaloniaObject? GetParent(AvaloniaObject child) => (child as ILogical)?.LogicalParent as AvaloniaObject;
        public static IEnumerable<object> GetChildren(AvaloniaObject parent) => (IEnumerable<object>?)(parent as ILogical)?.LogicalChildren ?? [];
    }

    public static class SystemParameters
    {
        private static bool? _moves;
        /// <summary>Pilihan "kurangi gerakan" di desktopnya.</summary>
        public static bool ClientAreaAnimation => _moves ??= Lekuk.Platform.DesktopChoices.AnimationsOn;
        public static bool HighContrast => false;
        public static double MinimumHorizontalDragDistance => 4;
        public static double MinimumVerticalDragDistance => 4;
        public static double VirtualScreenLeft => 0;
        public static double VirtualScreenTop => 0;
        public static double VirtualScreenWidth => WorkArea.Width;
        public static double VirtualScreenHeight => WorkArea.Height;
        public static Rect WorkArea { get { var a = Lekuk.Platform.DisplayInfo.WorkAreas().OrderByDescending(w => w.IsPrimary).First(); return new(a.Left / a.Scale, a.Top / a.Scale, a.Width / a.Scale, a.Height / a.Scale); } }
        public static event ComponentModel.PropertyChangedEventHandler? StaticPropertyChanged { add { } remove { } }
    }

    public static class SystemColors
    {
        public static IBrush HighlightBrush { get; } = new SolidColorBrush(Color.FromRgb(0x35, 0x84, 0xE4));
        public static IBrush HighlightTextBrush { get; } = new SolidColorBrush(Colors.White);
        public static IBrush GrayTextBrush { get; } = new SolidColorBrush(Color.FromRgb(0x6D, 0x6D, 0x6D));
        public static IBrush ControlBrush { get; } = new SolidColorBrush(Color.FromRgb(0xF0, 0xF0, 0xF0));
        public static IBrush WindowBrush { get; } = new SolidColorBrush(Colors.White);
        public static IBrush WindowTextBrush { get; } = new SolidColorBrush(Colors.Black);
        public static IBrush ActiveBorderBrush { get; } = new SolidColorBrush(Color.FromRgb(0xB4, 0xB4, 0xB4));
    }
}

namespace System.Windows.Data
{
    public enum BindingMode { OneWay, TwoWay, OneTime }
    public sealed class PropertyPath(AvaloniaProperty property) { public AvaloniaProperty Property => property; }
    public sealed class Binding
    {
        public Binding() { }
        public Binding(string name) => Name = name;
        public string? Name { get; }
        public object? Source { get; set; }
        public PropertyPath? Path { get; set; }
        public BindingMode Mode { get; set; }

        internal void Attach(Avalonia.Controls.Control target, AvaloniaProperty property)
        {
            var from = (AvaloniaObject)(Source ?? target);
            var what = Path?.Property ?? AvaloniaPropertyRegistry.Instance.FindRegistered(from, Name!)!;
            target.Bind(property, from.GetObservable(what));
        }
    }
}

namespace System.Windows.Markup
{
    [AttributeUsage(AttributeTargets.Class)] public sealed class MarkupExtensionReturnTypeAttribute(Type type) : Attribute { public Type Type => type; }
    [AttributeUsage(AttributeTargets.Property)] public sealed class ConstructorArgumentAttribute(string name) : Attribute { public string Name => name; }
    public abstract class MarkupExtension : Avalonia.Markup.Xaml.MarkupExtension;
}

namespace System.Windows.Controls
{
    /// <summary>TextChanged datang seketika seperti di WPF; milik Avalonia menunggu giliran berikutnya.</summary>
    public class TextBox : Avalonia.Controls.TextBox
    {
        protected override Type StyleKeyOverride => typeof(Avalonia.Controls.TextBox);
        public new event EventHandler<RoutedEventArgs>? TextChanged;

        public new string Text { get => base.Text ?? ""; set => base.Text = value; }
        public ScrollBarVisibility VerticalScrollBarVisibility { get => ScrollViewer.GetVerticalScrollBarVisibility(this); set => ScrollViewer.SetVerticalScrollBarVisibility(this, value); }
        public ScrollBarVisibility HorizontalScrollBarVisibility { get => ScrollViewer.GetHorizontalScrollBarVisibility(this); set => ScrollViewer.SetHorizontalScrollBarVisibility(this, value); }
        private ScrollViewer? View { get; set; }
        protected override void OnApplyTemplate(TemplateAppliedEventArgs e) { base.OnApplyTemplate(e); View = e.NameScope.Find<ScrollViewer>("PART_ScrollViewer"); }
        public double ExtentHeight => View?.Extent.Height ?? 0;
        public double ViewportHeight => View?.Viewport.Height ?? 0;
        public double VerticalOffset => View?.Offset.Y ?? 0;
        public void ScrollToHome() => View?.ScrollToHome();
        public void Select(int start, int length) => (SelectionStart, SelectionEnd) = (start, start + length);
        public int SelectionLength { get => Math.Abs(SelectionEnd - SelectionStart); set => SelectionEnd = SelectionStart + value; }
        public void ScrollToEnd() => View?.ScrollToEnd();
        public int LineCount => Text.Count(c => c == '\n') + 1;
        public void AppendText(string more) => Text += more;

        protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
        {
            base.OnPropertyChanged(change);
            if (change.Property == TextProperty && (change.OldValue as string ?? "") != (change.NewValue as string ?? "")) TextChanged?.Invoke(this, new RoutedEventArgs(null, this));
        }
    }

    public sealed class PasswordBox : TextBox
    {
        public PasswordBox() => PasswordChar = '●';
        public string Password { get => Text; set => Text = value; }
        public event EventHandler<RoutedEventArgs>? PasswordChanged { add => TextChanged += value; remove => TextChanged -= value; }
    }

    public static class ToolTipService
    {
        public static void SetInitialShowDelay(Avalonia.Controls.Control c, int milliseconds) => ToolTip.SetShowDelay(c, milliseconds);
        public static void SetPlacement(Avalonia.Controls.Control c, PlacementMode mode) => ToolTip.SetPlacement(c, mode);
        public static void SetShowOnDisabled(Avalonia.Controls.Control c, bool on) => ToolTip.SetShowOnDisabled(c, on);
    }
}

namespace System.Windows
{
    public enum FontNumeralAlignment { Normal, Proportional, Tabular }
}

namespace System.Windows.Documents
{
    /// <summary>Lebar angka yang tetap, lewat fitur hurufnya.</summary>
    public sealed class Typography(TextBlock text)
    {
        public static void SetNumeralAlignment(AvaloniaObject target, System.Windows.FontNumeralAlignment kind) => target.SetValue(TextElement.FontFeaturesProperty, kind == System.Windows.FontNumeralAlignment.Tabular ? FontFeatureCollection.Parse("+tnum") : null);
        public System.Windows.FontNumeralAlignment NumeralAlignment { set => text.FontFeatures = value == System.Windows.FontNumeralAlignment.Tabular ? FontFeatureCollection.Parse("+tnum") : null; }
    }
}
