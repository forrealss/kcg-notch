using System.Windows.Interop;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Platform.Storage;
using Lekuk.Platform;

namespace System.Windows
{
    public enum WindowStyle { None, SingleBorderWindow }
    public enum ResizeMode { NoResize, CanMinimize, CanResize }
    public enum MessageBoxButton { OK, OKCancel, YesNo = 4, YesNoCancel = 3 }
    public enum MessageBoxImage { None, Error = 16, Question = 32, Warning = 48, Information = 64 }
    public enum MessageBoxResult { None, OK, Cancel, Yes = 6, No = 7 }

    /// <summary>Jendela dengan letak dalam satuan WPF dan nomor jendela X11 yang siap sejak dibuat.</summary>
    public class Window : Avalonia.Controls.Window
    {
        private bool _source;
        private bool? _result;
        private double _left = double.NaN, _top = double.NaN;

        public Window()
        {
            Input.Mouse.Watch();
            Application.Current?.Add(this);
            Closed += (_, _) => Application.Current?.Remove(this);
            ScalingChanged += (_, _) => { var now = new DpiScale(RenderScaling, RenderScaling); OnDpiChanged(now, now); DpiChanged?.Invoke(this, EventArgs.Empty); };
            Opened += (_, _) => ContentRendered?.Invoke(this, EventArgs.Empty);
        }

        protected override Type StyleKeyOverride => typeof(Avalonia.Controls.Window);

        public event EventHandler? SourceInitialized, ContentRendered, DpiChanged;
        public new Hook<Action<object, DependencyPropertyChangedEventArgs>> IsVisibleChanged { get => ElementNames.Shown(this); set { } }
        public ThemeMode ThemeMode
        {
            set
            {
                RequestedThemeVariant = value.Variant ?? (Lekuk.Platform.WindowsTheme.AppsUseLight() ? Avalonia.Styling.ThemeVariant.Light : Avalonia.Styling.ThemeVariant.Dark);
                if (_fluent) return;
                _fluent = true;
                var home = new Uri("avares://kcgnotch/");
                Resources.MergedDictionaries.Insert(0, new Avalonia.Markup.Xaml.Styling.ResourceInclude(home) { Source = new Uri(home, "Khusus/Fluent.axaml") });
                if (Background is null || !IsSet(BackgroundProperty)) this.SetResourceReference(BackgroundProperty, "WindowFill");
                if (!IsSet(ForegroundProperty)) this.SetResourceReference(ForegroundProperty, "TextFillColorPrimaryBrush");
            }
        }
        private bool _fluent;
        public event EventHandler? StateChanged { add => PropertyChanged += Wrap(value!); remove { } }
        private EventHandler<AvaloniaPropertyChangedEventArgs> Wrap(EventHandler f) => (s, e) => { if (e.Property == WindowStateProperty) f(s, EventArgs.Empty); };

        public WindowStyle WindowStyle { set => WindowDecorations = value == WindowStyle.None ? WindowDecorations.None : WindowDecorations.Full; }
        public ResizeMode ResizeMode { set => (CanResize, CanMaximize) = (value == ResizeMode.CanResize, value == ResizeMode.CanResize); }
        public bool AllowsTransparency { set { if (!value) return; (TransparencyLevelHint, TransparencyBackgroundFallback) = ([WindowTransparencyLevel.Transparent], Avalonia.Media.Brushes.Transparent); Lekuk.App.ClickArea.Watch(this); } }
        public Visibility Visibility { get => IsVisible ? Visibility.Visible : Visibility.Collapsed; set { if (value == Visibility.Visible) { if (!IsVisible) Show(); } else if (IsVisible) Hide(); } }
        public new Avalonia.Controls.WindowBase? Owner { get => _owner ?? base.Owner as Avalonia.Controls.WindowBase; set => _owner = value; }
        private Avalonia.Controls.WindowBase? _owner;
        public double ActualWidth => Bounds.Width;
        public double ActualHeight => Bounds.Height;
        /// <summary>Tanpa layar (saat diperiksa) tidak ada nomor dari sistem, jadi dibuatkan nomor pengganti.</summary>
        internal nint Id => TryGetPlatformHandle()?.Handle is { } handle and not 0 ? handle : _stand ??= Messages.NewReceiver();
        private nint? _stand;

        public double Left { get => double.IsNaN(_left) ? Position.X / DesktopScaling : _left; set { _left = value; Place(); } }
        public double Top { get => double.IsNaN(_top) ? Position.Y / DesktopScaling : _top; set { _top = value; Place(); } }
        private void Place()
        {
            if (double.IsNaN(_left) || double.IsNaN(_top)) return;
            WindowStartupLocation = WindowStartupLocation.Manual;
            Position = new((int)Math.Round(_left * DesktopScaling), (int)Math.Round(_top * DesktopScaling));
        }

        internal void EnsureSource()
        {
            if (_source) return;
            _source = true;
            if (WindowStartupLocation == WindowStartupLocation.Manual && WindowDecorations == WindowDecorations.None) Position = Position;
            OnSourceInitialized(EventArgs.Empty);
        }

        protected virtual void OnSourceInitialized(EventArgs e) => SourceInitialized?.Invoke(this, e);
        protected virtual void OnDpiChanged(DpiScale oldDpi, DpiScale newDpi) { }

        public new void Show()
        {
            EnsureSource();
            if (_owner is Avalonia.Controls.Window { IsVisible: true } owner && !IsVisible) base.Show(owner); else base.Show();
        }

        public bool? DialogResult { get => _result; set { _result = value; Close(); } }

        /// <summary>Menunggu sampai jendelanya ditutup, sementara jendela lain tetap hidup.</summary>
        public bool? ShowDialog()
        {
            EnsureSource();
            var parent = _owner as Avalonia.Controls.Window ?? Application.Current?.Windows.LastOrDefault(w => w != this && w.IsActive);
            Wait.For(parent is { IsVisible: true } ? ShowDialog(parent) : Alone());
            return _result;

            Task Alone()
            {
                var done = new TaskCompletionSource();
                Closed += (_, _) => done.TrySetResult();
                base.Show();
                return done.Task;
            }
        }

        public void DragMove() { if (Input.Mouse.LastPress is { } press) BeginMoveDrag(press); }
        public static Window? GetWindow(AvaloniaObject child) => child is Visual v ? TopLevel.GetTopLevel(v) as Window : null;
        public new bool Activate() { base.Activate(); OverlayWindow.Activate(Id); return true; }
    }

    /// <summary>Menunggu pekerjaan tak serempak dari kode serempak, tanpa membekukan tampilan.</summary>
    internal static class Wait
    {
        internal static void For(Task work)
        {
            if (work.IsCompleted) return;
            var frame = new Avalonia.Threading.DispatcherFrame();
            work.ContinueWith(_ => frame.Continue = false, TaskScheduler.FromCurrentSynchronizationContext());
            Dispatcher.UIThread.PushFrame(frame);
        }

        internal static T? For<T>(Task<T> work) { For((Task)work); return work.IsCompletedSuccessfully ? work.Result : default; }
    }

    public class Application : Avalonia.Application
    {
        private readonly List<Window> _windows = [];
        public static new Application? Current => Avalonia.Application.Current as Application;
        public IReadOnlyList<Window> Windows => _windows;
        public event EventHandler<DispatcherUnhandledExceptionEventArgs>? DispatcherUnhandledException
        {
            add => Dispatcher.UIThread.UnhandledException += (_, e) => { var made = new DispatcherUnhandledExceptionEventArgs(e.Exception); value?.Invoke(this, made); e.Handled = made.Handled; };
            remove { }
        }
        internal void Add(Window window) => _windows.Add(window);
        internal void Remove(Window window) => _windows.Remove(window);
        public void Shutdown(int code = 0) => (ApplicationLifetime as IClassicDesktopStyleApplicationLifetime)?.Shutdown(code);
        public object? TryFindResource(object key) => ElementNames.Find(this, key);
        public object FindResource(object key) => TryFindResource(key) ?? throw new KeyNotFoundException(key.ToString());
    }

    public sealed class DispatcherUnhandledExceptionEventArgs(Exception error) : EventArgs { public Exception Exception => error; public bool Handled { get; set; } }

    [Flags] public enum MessageBoxOptions { None = 0, RightAlign = 1, RtlReading = 2 }

    /// <summary>Pertanyaan singkat di jendela sendiri.</summary>
    public static class MessageBox
    {
        public static MessageBoxResult Show(string text, string title, MessageBoxButton buttons, MessageBoxImage image, MessageBoxResult initial, MessageBoxOptions options) => Show(null, text, title, buttons, image, initial, options);

        public static MessageBoxResult Show(Window? owner, string text, string title, MessageBoxButton buttons, MessageBoxImage image, MessageBoxResult initial, MessageBoxOptions options)
        {
            var result = buttons is MessageBoxButton.YesNo ? MessageBoxResult.No : buttons is MessageBoxButton.OK ? MessageBoxResult.OK : MessageBoxResult.Cancel;
            var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, HorizontalAlignment = HorizontalAlignment.Right };
            var body = new StackPanel { Margin = new Thickness(20), Spacing = 18, Children = { new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap, MaxWidth = 420 }, row } };
            var window = new Window
            {
                Title = title, Content = body, SizeToContent = SizeToContent.WidthAndHeight, CanResize = false, ShowInTaskbar = owner is null, Owner = owner, MinWidth = 280, Topmost = true,
                WindowStartupLocation = owner is null ? WindowStartupLocation.CenterScreen : WindowStartupLocation.CenterOwner,
                FlowDirection = options.HasFlag(MessageBoxOptions.RtlReading) ? FlowDirection.RightToLeft : FlowDirection.LeftToRight,
            };
            (string, MessageBoxResult)[] choices = buttons switch
            {
                MessageBoxButton.YesNo => [(T("Ya"), MessageBoxResult.Yes), (T("Jangan"), MessageBoxResult.No)],
                MessageBoxButton.YesNoCancel => [(T("Ya"), MessageBoxResult.Yes), (T("Jangan"), MessageBoxResult.No), (T("Batal"), MessageBoxResult.Cancel)],
                MessageBoxButton.OKCancel => [(T("OK"), MessageBoxResult.OK), (T("Batal"), MessageBoxResult.Cancel)],
                _ => [(T("OK"), MessageBoxResult.OK)],
            };
            foreach (var (name, value) in choices)
            {
                var button = new Button { Content = name, MinWidth = 76, HorizontalContentAlignment = HorizontalAlignment.Center, IsCancel = value == result, IsDefault = value is MessageBoxResult.OK or MessageBoxResult.Yes };
                button.Click += (_, _) => { result = value; window.Close(); };
                row.Children.Add(button);
            }
            window.ShowDialog();
            return result;
        }
    }

    [Flags] public enum DragDropEffects { None = 0, Copy = 1, Move = 2, Link = 4 }

    public static class DataFormats { public const string FileDrop = "FileDrop", UnicodeText = "Text", Text = "Text", Bitmap = "Bitmap"; }

    public interface IDataObject { bool GetDataPresent(string format); object? GetData(string format); }

    public sealed class DataObject : IDataObject
    {
        private readonly Dictionary<string, object> _items = [];
        public DataObject() { }
        public DataObject(string format, object value) => _items[format] = value;
        public void SetData(string format, object value) => _items[format] = value;
        public void SetText(string text) => _items[DataFormats.Text] = text;
        public void SetImage(Bitmap image) => _items[DataFormats.Bitmap] = image;
        public void SetFileDropList(Collections.Specialized.StringCollection files) => _items[DataFormats.FileDrop] = files.Cast<string>().ToArray();
        public bool GetDataPresent(string format) => _items.ContainsKey(format);
        public object? GetData(string format) => _items.GetValueOrDefault(format);

        internal static async Task<DataTransfer> PackAsync(IDataObject data, TopLevel? top)
        {
            var made = new DataTransfer();
            if (data.GetData(DataFormats.Text) is string text) made.Add(DataTransferItem.CreateText(text));
            if (data.GetData(DataFormats.Bitmap) is Bitmap image) { var item = new DataTransferItem(); item.SetBitmap(image); made.Add(item); }
            foreach (string path in data.GetData(DataFormats.FileDrop) as string[] ?? [])
            {
                IStorageItem? file = top is null ? null : Directory.Exists(path) ? await top.StorageProvider.TryGetFolderFromPathAsync(path) : await top.StorageProvider.TryGetFileFromPathAsync(path);
                if (file is not null) made.Add(DataTransferItem.CreateFile(file));
            }
            return made;
        }
    }

    internal sealed class ReceivedData(IDataTransfer raw) : IDataObject
    {
        public bool GetDataPresent(string format) => format switch { DataFormats.FileDrop => raw.Contains(DataFormat.File), DataFormats.Bitmap => raw.Contains(DataFormat.Bitmap), DataFormats.Text => raw.Contains(DataFormat.Text), _ => raw.Formats.Any(f => f.Identifier == format) };
        public object? GetData(string format) => format switch { DataFormats.FileDrop => raw.TryGetFiles()?.Select(f => f.TryGetLocalPath()).OfType<string>().ToArray(), DataFormats.Bitmap => raw.TryGetBitmap(), DataFormats.Text => raw.TryGetText(), _ => null };
    }

    public sealed class DragEventArgs(Avalonia.Input.DragEventArgs raw)
    {
        public IDataObject Data { get; } = new ReceivedData(raw.DataTransfer);
        public DragDropEffects Effects { get => (DragDropEffects)(int)raw.DragEffects; set => raw.DragEffects = (Avalonia.Input.DragDropEffects)(int)value; }
        public DragDropEffects AllowedEffects => DragDropEffects.Copy | DragDropEffects.Move | DragDropEffects.Link;
        public bool Handled { get => raw.Handled; set => raw.Handled = value; }
        public object? OriginalSource => raw.Source;
        public object? Source => raw.Source;
        public Point GetPosition(Visual to) => raw.GetPosition(to);
    }

    public static class DragDrop
    {
        public static DragDropEffects DoDragDrop(AvaloniaObject source, object data, DragDropEffects allowed)
        {
            if (Input.Mouse.LastPress is not { } press) return DragDropEffects.None;
            var top = source is Visual v ? TopLevel.GetTopLevel(v) : null;
            return (DragDropEffects)(int)Wait.For(RunAsync());

            async Task<Avalonia.Input.DragDropEffects> RunAsync() =>
                await Avalonia.Input.DragDrop.DoDragDropAsync(press, await DataObject.PackAsync(data as IDataObject ?? new DataObject(DataFormats.Text, data), top), (Avalonia.Input.DragDropEffects)(int)allowed);
        }
    }

    /// <summary>Clipboard dengan panggilan serempak seperti WPF.</summary>
    public static class Clipboard
    {
        private static TopLevel? Top => Application.Current?.Windows.FirstOrDefault(w => w.IsVisible) ?? Application.Current?.Windows.FirstOrDefault();
        private static IClipboard? Raw => Top?.Clipboard;
        private static T? Ask<T>(Func<IClipboard, Task<T>> ask) => Raw is { } board ? Wait.For(ask(board)) : default;

        public static bool ContainsText() => Ask(async b => (await b.GetDataFormatsAsync()).Contains(DataFormat.Text));
        public static bool ContainsImage() => Ask(async b => (await b.GetDataFormatsAsync()).Contains(DataFormat.Bitmap));
        public static bool ContainsFileDropList() => Ask(async b => (await b.GetDataFormatsAsync()).Contains(DataFormat.File));
        public static string GetText() => Ask(b => b.TryGetTextAsync()) ?? "";
        public static Bitmap? GetImage() => Ask(b => b.TryGetBitmapAsync());
        public static Collections.Specialized.StringCollection GetFileDropList()
        {
            var list = new Collections.Specialized.StringCollection();
            foreach (var file in Ask(b => b.TryGetFilesAsync()) ?? []) if (file.TryGetLocalPath() is { } path) list.Add(path);
            return list;
        }
        public static IDataObject? GetDataObject() => Ask(async b => (IDataObject)new Snapshot([.. (await b.GetDataFormatsAsync()).Select(f => f.Identifier)], await b.GetDataFormatsAsync()));
        public static void SetText(string text) { if (Raw is { } b) Wait.For(b.SetTextAsync(text)); }
        public static void SetImage(Bitmap image) { if (Raw is { } b) Wait.For(b.SetBitmapAsync(image)); }
        public static void SetFileDropList(Collections.Specialized.StringCollection files) => SetDataObject(new DataObject(DataFormats.FileDrop, files.Cast<string>().ToArray()));
        public static void SetDataObject(object data, bool copy = true)
        {
            if (Raw is not { } b) return;
            Wait.For(RunAsync());
            async Task RunAsync() => await b.SetDataAsync(await DataObject.PackAsync(data as IDataObject ?? new DataObject(DataFormats.Text, data), Top));
        }

        private sealed class Snapshot(string[] names, IReadOnlyList<DataFormat> formats) : IDataObject
        {
            public bool GetDataPresent(string format) => names.Contains(format) || format switch { DataFormats.Text => formats.Contains(DataFormat.Text), DataFormats.Bitmap => formats.Contains(DataFormat.Bitmap), DataFormats.FileDrop => formats.Contains(DataFormat.File), _ => false };
            public object? GetData(string format) => null;
        }
    }
}

namespace System.Windows.Interop
{
    public sealed class WindowInteropHelper(Avalonia.Controls.Window window)
    {
        public nint Handle => window is Window own ? own.Id : window.TryGetPlatformHandle()?.Handle ?? 0;
        public nint EnsureHandle() { (window as Window)?.EnsureSource(); return Handle; }
    }

    public sealed class HwndSourceParameters(string name) { public string Name => name; public nint ParentWindow { get; set; } public int WindowStyle { get; set; } public int Width { get; set; } public int Height { get; set; } }
    public delegate nint HwndSourceHook(nint hwnd, int message, nint w, nint l, ref bool handled);

    /// <summary>Penerima pesan sistem. Di Linux pesannya dibuat Lekuk.Linux dari event X11.</summary>
    public sealed class HwndSource : IDisposable
    {
        private static readonly Dictionary<nint, HwndSource> All = [];
        private readonly List<HwndSourceHook> _hooks = [];

        static HwndSource() => Messages.Posted += (window, message, w, l) => Dispatcher.UIThread.Post(() => Send(window, message, w, l), DispatcherPriority.Normal);

        public HwndSource(HwndSourceParameters parameters) : this(Messages.NewReceiver()) { }
        private HwndSource(nint handle) => All[Handle = handle] = this;

        public nint Handle { get; }
        public Dispatcher Dispatcher => Dispatcher.UIThread;
        public void AddHook(HwndSourceHook hook) => _hooks.Add(hook);
        public void RemoveHook(HwndSourceHook hook) => _hooks.Remove(hook);
        public static HwndSource FromHwnd(nint handle) => All.TryGetValue(handle, out var found) ? found : new(handle);

        private static void Send(nint window, int message, nint w, nint l)
        {
            if (!All.TryGetValue(window, out var source)) return;
            bool handled = false;
            foreach (var hook in source._hooks.ToArray()) if (!handled) hook(window, message, w, l, ref handled);
        }

        public void Dispose() { All.Remove(Handle); _hooks.Clear(); }
    }
}

namespace Microsoft.Win32
{
    using System.Windows;

    public enum UserPreferenceCategory { General, Desktop, Other }
    public sealed class UserPreferenceChangedEventArgs(UserPreferenceCategory category) : EventArgs { public UserPreferenceCategory Category => category; }
    public delegate void UserPreferenceChangedEventHandler(object sender, UserPreferenceChangedEventArgs e);
    public enum SessionSwitchReason { SessionLock, SessionUnlock }
    public sealed class SessionSwitchEventArgs(SessionSwitchReason reason) : EventArgs { public SessionSwitchReason Reason => reason; }
    public delegate void SessionSwitchEventHandler(object sender, SessionSwitchEventArgs e);
    public enum PowerModes { Resume, Suspend, StatusChange }
    public sealed class PowerModeChangedEventArgs(PowerModes mode) : EventArgs { public PowerModes Mode => mode; }
    public delegate void PowerModeChangedEventHandler(object sender, PowerModeChangedEventArgs e);

    public static class SystemEvents
    {
        private static UserPreferenceChangedEventHandler? _preference;
        private static System.Threading.Timer? _watch;
        private static bool _light;

        /// <summary>Terang atau gelapnya desktop diperiksa tiap beberapa detik, selama ada yang mendengarkan.</summary>
        public static event UserPreferenceChangedEventHandler? UserPreferenceChanged
        {
            add
            {
                _preference += value;
                _light = WindowsTheme.AppsUseLight();
                _watch ??= new(_ => { bool now = WindowsTheme.AppsUseLight(); if (now == _light) return; _light = now; _preference?.Invoke(typeof(SystemEvents), new(UserPreferenceCategory.General)); }, null, 4000, 4000);
            }
            remove { _preference -= value; if (_preference is null) { _watch?.Dispose(); _watch = null; } }
        }
        public static event SessionSwitchEventHandler? SessionSwitch { add { } remove { } }
        public static event PowerModeChangedEventHandler? PowerModeChanged { add { } remove { } }
        public static event EventHandler? DisplaySettingsChanged;
        internal static void DisplayChanged() => DisplaySettingsChanged?.Invoke(typeof(SystemEvents), EventArgs.Empty);
    }

    public abstract class FileDialog
    {
        public string Title { get; set; } = "";
        public string Filter { get; set; } = "";
        public string FileName { get; set; } = "";
        public string[] FileNames { get; protected set; } = [];
        public bool Multiselect { get; set; }
        public string InitialDirectory { get; set; } = "";
        public string DefaultExt { get; set; } = "";
        public bool AddExtension { get; set; }
        public bool OverwritePrompt { get; set; }
        public bool CheckFileExists { get; set; }
        public bool DereferenceLinks { get; set; }

        public bool? ShowDialog(Avalonia.Controls.Window? owner = null)
        {
            var top = owner ?? Application.Current?.Windows.FirstOrDefault(w => w.IsActive) ?? Application.Current?.Windows.FirstOrDefault(w => w.IsVisible);
            if (top is null) return false;
            FileNames = Wait.For(AskAsync(top.StorageProvider)) ?? [];
            if (FileNames.Length > 0) FileName = FileNames[0];
            return FileNames.Length > 0;
        }

        private protected abstract Task<string[]> AskAsync(IStorageProvider from);
        private protected async Task<IStorageFolder?> StartAsync(IStorageProvider from) => InitialDirectory.Length > 0 ? await from.TryGetFolderFromPathAsync(InitialDirectory) : null;
        private protected static string[] Paths(IEnumerable<IStorageItem> items) => [.. items.Select(i => i.TryGetLocalPath()).OfType<string>()];

        /// <summary>Filter WPF berbentuk "Gambar|*.png;*.jpg|Semua|*.*".</summary>
        private protected FilePickerFileType[] Types() => [.. Filter.Split('|').Chunk(2).Where(p => p.Length == 2).Select(p => new FilePickerFileType(p[0]) { Patterns = [.. p[1].Split(';').Select(m => m == "*.*" ? "*" : m)] })];
    }

    public sealed class OpenFileDialog : FileDialog
    {
        private protected override async Task<string[]> AskAsync(IStorageProvider from) => Paths(await from.OpenFilePickerAsync(new() { Title = Title, AllowMultiple = Multiselect, FileTypeFilter = Types(), SuggestedStartLocation = await StartAsync(from) }));
    }

    public sealed class SaveFileDialog : FileDialog
    {
        private protected override async Task<string[]> AskAsync(IStorageProvider from) =>
            await from.SaveFilePickerAsync(new() { Title = Title, SuggestedFileName = FileName, DefaultExtension = DefaultExt.TrimStart('.'), FileTypeChoices = Types(), SuggestedStartLocation = await StartAsync(from) }) is { } file ? Paths([file]) : [];
    }

    public sealed class OpenFolderDialog : FileDialog
    {
        public string FolderName { get => FileName; set => FileName = value; }
        public string[] FolderNames => FileNames;
        private protected override async Task<string[]> AskAsync(IStorageProvider from) => Paths(await from.OpenFolderPickerAsync(new() { Title = Title, AllowMultiple = Multiselect, SuggestedStartLocation = await StartAsync(from) }));
    }
}

namespace System.Media
{
    /// <summary>Memutar suara WAV lewat pemutar bawaan desktop.</summary>
    public sealed class SoundPlayer : IDisposable
    {
        private readonly byte[] _wave;
        private SoundOutput? _playing;
        public SoundPlayer(IO.Stream wave) { using var copy = new IO.MemoryStream(); wave.CopyTo(copy); _wave = copy.ToArray(); }
        public SoundPlayer(string path) => _wave = IO.File.ReadAllBytes(path);
        public void Play() { Stop(); _playing = SoundOutput.Play(_wave); }
        public void PlaySync() { Stop(); using var done = new ManualResetEventSlim(); _playing = SoundOutput.Play(_wave, ended: done.Set); if (_playing is not null) done.Wait(TimeSpan.FromMinutes(2)); }
        public void PlayLooping() { Stop(); _playing = SoundOutput.Play(_wave, loop: true); }
        public void Stop() { _playing?.Dispose(); _playing = null; }
        public void Dispose() { } // bunyinya dibiarkan selesai, sama seperti di Windows
    }

    public sealed class SystemSound(string name) { public void Play() => SoundOutput.PlayNamed(name); }
    public static class SystemSounds { public static SystemSound Asterisk { get; } = new("dialog-information"); public static SystemSound Exclamation { get; } = new("dialog-warning"); public static SystemSound Beep { get; } = new("bell"); }
}

namespace System.Windows.Media
{
    /// <summary>Pemutar berkas suara, misalnya azan.</summary>
    public sealed class MediaPlayer
    {
        private SoundOutput? _playing;
        private string? _path;
        private DateTime _from;
        public TimeSpan Position => _playing is null ? default : DateTime.UtcNow - _from;
        public double Volume { get; set; } = 1;
        public event EventHandler? MediaEnded, MediaOpened;
        public event EventHandler<ExceptionEventArgs>? MediaFailed;
        public void Open(Uri file) { _path = file.IsAbsoluteUri ? file.LocalPath : file.OriginalString; MediaOpened?.Invoke(this, EventArgs.Empty); }
        public void Play()
        {
            Stop();
            if (_path is null) return;
            _playing = SoundOutput.PlayFile(_path, Volume, () => Dispatcher.UIThread.Post(() => MediaEnded?.Invoke(this, EventArgs.Empty)));
            _from = DateTime.UtcNow;
            if (_playing is null) MediaFailed?.Invoke(this, new(new IO.IOException(_path)));
        }
        public void Pause() => Stop();
        public void Stop() { _playing?.Dispose(); _playing = null; }
        public void Close() { Stop(); _path = null; }
    }

    public sealed class ExceptionEventArgs(Exception error) : EventArgs { public Exception ErrorException => error; }
}
