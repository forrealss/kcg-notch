using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using Lekuk.App.Ui;
using Lekuk.Platform;

namespace Lekuk.App.Docking;

/// <summary>Jendela yang dipanggil sebentar dari keyboard, diketiki, lalu ditinggal: Menu Mulai dan Spotlight. Klik di mana pun di luarnya menutupnya.</summary>
public abstract class SummonedWindow : Window
{
    protected readonly AppServices App;
    protected readonly TextBox Box;
    private nint _before;
    private bool _closing, _opening, _outside;

    protected SummonedWindow(AppServices app, string title, string hint, double fontSize)
    {
        App = app;
        (Title, WindowStyle, AllowsTransparency, Background, ResizeMode) = (title, WindowStyle.None, true, Brushes.Transparent, ResizeMode.NoResize);
        (ShowInTaskbar, UseLayoutRounding, WindowStartupLocation, Topmost) = (false, true, WindowStartupLocation.Manual, true);
        Resources.MergedDictionaries.Add(Native.Dictionary("Ui/Implicit.xaml"));
        Resources["KeyboardMode"] = true;
        this.SetResourceReference(FontFamilyProperty, "TextFont");
        this.SetResourceReference(ForegroundProperty, "Fg");
        Box = new TextBox { FontSize = fontSize, MaxLength = 200, Tag = hint };
        AutomationProperties.SetName(Box, hint);

        this.PreviewTextInput += (_, e) =>
        {
            // Mengetik di mana saja langsung mencari.
            if (Box.IsKeyboardFocused || string.IsNullOrWhiteSpace(e.Text) || char.IsControl(e.Text[0])) return;
            e.Handled = true;
            Box.Focus();
            Box.Text += e.Text;
            Box.CaretIndex = Box.Text.Length;
        };
        SourceInitialized += (_, _) => Guard.Keep(this, () => Dismiss(true));
        Deactivated += (_, _) => Dismiss(false);
        App.Foreground.Changed += hwnd => { if (IsOpen && !Passive && hwnd != Hwnd && !_opening && Flyout.On(this) is null) Dismiss(false); };
        this.IsVisibleChanged += (_, _) => { if (IsVisible) InputManager.Current.PostProcessInput += OnAnyInput; else InputManager.Current.PostProcessInput -= OnAnyInput; };
    }

    internal bool Passive { get; init; }
    public bool IsOpen => IsVisible && !_closing;
    protected nint Hwnd { get; private set; }
    /// <summary>Yang memudar saat jendelanya ditutup.</summary>
    protected abstract UIElement Face { get; }
    /// <summary>Dipanggil begitu jendelanya mulai menutup.</summary>
    protected virtual void Leaving() { }

    /// <summary>Langkah pertama membuka: mengingat jendela yang sedang dipakai dan mengosongkan ketikan.</summary>
    protected void Begin()
    {
        Hwnd = new WindowInteropHelper(this).EnsureHandle();
        _before = OverlayWindow.Foreground();
        (_closing, _opening) = (false, true);
        Box.Text = "";
    }

    /// <summary>Langkah terakhir membuka, setelah jendelanya tampil.</summary>
    /// <returns>Salah bila fokusnya tidak bisa diambil; jendelanya sudah ditutup lagi.</returns>
    protected async Task<bool> SettleAsync()
    {
        bool taken = await TakeFocusAsync();
        _opening = false;
        if (!taken) Dismiss(false);
        return taken;
    }

    /// <summary>Windows menolak memindahkan fokus selama aplikasi lain sedang membuka menunya; dicoba lagi setelah menunya tertutup.</summary>
    private async Task<bool> TakeFocusAsync()
    {
        for (int i = 0; i < 8; i++)
        {
            Activate();
            OverlayWindow.Activate(Hwnd);
            Box.Focus();
            if (OverlayWindow.Foreground() is var front && (front == Hwnd || front == 0)) return true;
            InputSender.Press(RawKeys.Unassigned);
            await Task.Delay(30);
        }
        return false;
    }

    // Klik di Dock, bar, atau notch tidak mengambil fokus dari jendela ini. Baru ditutup setelah kliknya selesai: bila yang diklik tombol pembukanya, tombol itu sendiri yang menutupnya.
    private void OnAnyInput(object sender, ProcessInputEventArgs e)
    {
        if (e.StagingItem.Input is not MouseButtonEventArgs click) return;
        if (click.RoutedEvent == Mouse.PreviewMouseDownEvent) _outside = IsOpen && Mouse.DirectlyOver is DependencyObject over && GetWindow(over) is { } other && other != this;
        else if (_outside && (click.RoutedEvent == Mouse.MouseUpEvent || click.RoutedEvent == Mouse.PreviewMouseUpEvent && click.Handled))
        {
            _outside = false;
            if (!_opening) Dismiss(false);
        }
    }

    /// <param name="handBack">Fokus kembali ke jendela yang tadi dipakai.</param>
    public async void Dismiss(bool handBack)
    {
        if (!IsOpen || Passive) return;
        _closing = true;
        Leaving();
        if (handBack) AppWindows.HandBack(_before);
        Face.Play(OpacityProperty, 0, 110);
        await Task.Delay(Motion.Time(120));
        if (_closing) Hide();
    }
}
