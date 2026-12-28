using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Threading;
using Lekuk.App.Linux;
using Lekuk.Core;
using Lekuk.Core.Media;
using Lekuk.Linux;

namespace Lekuk.Linux.Tests;

public static class HeadlessApp
{
    public static AppBuilder BuildAvaloniaApp() => AppBuilder.Configure<App.Linux.App>().UseSkia().UseHarfBuzz().UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false });
}

public sealed class NotchWindowTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("lekuk-notch-").FullName;
    private readonly HeadlessUnitTestSession _session = HeadlessUnitTestSession.StartNew(typeof(HeadlessApp));

    public NotchWindowTests()
    {
        foreach (var (file, text) in new[]
        {
            ("proc/meminfo", "MemTotal: 16777216 kB\nMemAvailable: 9000000 kB"), ("sys/class/power_supply/BAT0/type", "Battery"), ("sys/class/power_supply/BAT0/capacity", "80"),
            ("sys/class/power_supply/BAT0/status", "Discharging"), ("sys/class/hwmon/hwmon0/name", "coretemp"), ("sys/class/hwmon/hwmon0/temp1_input", "54000"),
        })
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Path.Combine(_root, file))!);
            File.WriteAllText(Path.Combine(_root, file), text);
        }
    }

    public void Dispose()
    {
        _session.Dispose();
        Directory.Delete(_root, true);
    }

    private sealed class FakePlayer : IMediaPlayer
    {
        public List<string> Calls { get; } = [];
        public event Action<MediaInfo?, byte[]?>? Changed;
        public void Raise(MediaInfo? media) => Changed?.Invoke(media, null);
        public Task StartAsync() => Task.CompletedTask;
        public Task PlayPause() => Note("PlayPause");
        public Task Play() => Note("Play");
        public Task Pause() => Note("Pause");
        public Task Next() => Note("Next");
        public Task Previous() => Note("Previous");
        public Task Seek(TimeSpan position) => Note("Seek");
        private Task Note(string call) { Calls.Add(call); return Task.CompletedTask; }
        public void Dispose() { }
    }

    private static readonly MediaInfo Song = new("spotify", "Judul Lagu yang Cukup Panjang", "Penyanyi", "Album") { IsPlaying = true, CanNext = true, CanPrevious = true, CanSeek = true, Duration = TimeSpan.FromMinutes(4), Position = TimeSpan.FromMinutes(1), PositionAt = DateTimeOffset.Now };

    private Task Run(Func<NotchWindow, FakePlayer, Task> test, AppSettings? settings = null) => _session.Dispatch(async () =>
    {
        var player = new FakePlayer();
        var window = new NotchWindow(settings ?? new(), player, new SystemReader(_root));
        window.Show();
        await test(window, player);
        window.Close();
        return true;
    }, default);

    /// <summary>Menunggu gerakannya selesai, dengan batas waktu.</summary>
    private static async Task Until(Func<bool> done)
    {
        for (int i = 0; i < 300 && !done(); i++)
        {
            await Task.Delay(10);
            Dispatcher.UIThread.RunJobs();
            AvaloniaHeadlessPlatform.ForceRenderTimerTick();
        }
        Assert.True(done());
    }

    // LEKUK_GAMBAR menyimpan tampilannya untuk diperiksa dengan mata.
    private static void Picture(NotchWindow window, string name)
    {
        string? folder = Environment.GetEnvironmentVariable("LEKUK_GAMBAR");
        if (folder is not null) window.Background = Avalonia.Media.Brushes.SteelBlue; // supaya bentuk notch hitamnya terlihat
        var frame = window.CaptureRenderedFrame();
        Assert.NotNull(frame);
        if (folder is not null) frame.Save(Path.Combine(folder, name + ".png"), Avalonia.Media.Imaging.PngBitmapEncoderOptions.Default);
    }

    private static Point Middle(NotchWindow w, double y = 15) => new(w.Width / 2, y);

    [Fact]
    public Task Hover_opens_and_leaving_closes() => Run(async (window, _) =>
    {
        Assert.Equal(WindowTransparencyLevel.Transparent, Assert.Single(window.TransparencyLevelHint));
        Picture(window, "tertutup");
        window.MouseMove(Middle(window));
        await Until(() => window.Shape.Progress == 1);
        Picture(window, "musik-kosong");
        window.MouseMove(new Point(2, window.Height - 2));
        await Until(() => window.Shape.Progress == 0);
        Assert.False(window.Controller.IsOpen);
    });

    [Fact]
    public Task Empty_area_beside_the_notch_does_nothing() => Run(async (window, _) =>
    {
        window.MouseMove(new Point(20, 15));
        window.MouseDown(new Point(20, 15), MouseButton.Left);
        window.MouseUp(new Point(20, 15), MouseButton.Left);
        await Task.Delay(250);
        Dispatcher.UIThread.RunJobs();
        Assert.False(window.Controller.IsOpen);
    });

    [Fact]
    public Task Playing_song_shows_in_the_bar_and_the_page() => Run(async (window, player) =>
    {
        double before = window.Shape.ClosedWidth;
        Assert.Contains("80%", window.Idle.Summary);
        player.Raise(Song);
        await Until(() => window.Idle.Summary.Contains("Judul Lagu"));
        Assert.True(window.Shape.ClosedWidth > before + 40, $"{before} -> {window.Shape.ClosedWidth}");
        Picture(window, "tertutup-musik");
        window.MouseMove(Middle(window));
        await Until(() => window.Shape.Progress == 1);
        Picture(window, "musik");
        window.ShowSystem();
        Dispatcher.UIThread.RunJobs();
        Picture(window, "sistem");
        Assert.Empty(player.Calls); // memperlihatkan lagu tidak boleh menggeser atau menjedanya
        player.Raise(null);
        await Until(() => !window.Idle.Summary.Contains("Judul Lagu"));
    });

    [Fact]
    public Task Broken_cover_falls_back_to_the_icon() => Run((window, _) =>
    {
        window.Play(Song, [1, 2, 3, 4]);
        Picture(window, "sampul-rusak");
        return Task.CompletedTask;
    });

    [Fact]
    public Task Light_floating_notch_opens_on_click() => Run(async (window, _) =>
    {
        window.MouseMove(Middle(window, 20));
        await Task.Delay(200);
        Dispatcher.UIThread.RunJobs();
        Assert.False(window.Controller.IsOpen);
        window.MouseDown(Middle(window, 20), MouseButton.Left);
        window.MouseUp(Middle(window, 20), MouseButton.Left);
        await Until(() => window.Shape.Progress == 1);
        Picture(window, "terang-melayang");
    }, new() { Theme = NotchTheme.Light, Style = NotchStyle.Floating, Trigger = NotchTrigger.Click });
}
