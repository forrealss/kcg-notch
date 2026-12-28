using Avalonia;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Threading;
using Lekuk.App;
using Lekuk.App.Ui;
using Lekuk.Core;

namespace Lekuk.Linux.Tests;

public static class HeadlessApp
{
    public static AppBuilder BuildAvaloniaApp() => AppBuilder.Configure<App.App>().UseSkia().UseHarfBuzz().With(Fonts.Options()).UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false });
}

/// <summary>Notch dibuka dan ditutup dengan mouse sungguhan. Isi halamannya diperiksa Lekuk.Linux.Gambar.</summary>
public sealed class NotchWindowTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("lekuk-notch-").FullName;
    private readonly HeadlessUnitTestSession _session = HeadlessUnitTestSession.StartNew(typeof(HeadlessApp));

    public void Dispose()
    {
        _session.Dispose();
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        Directory.Delete(_folder, true);
    }

    private Task Run(Action<AppSettings> set, Func<NotchWindow, Task> test) => _session.Dispatch(async () =>
    {
        using var services = App.App.CreateServices(_folder);
        services.Settings.Update(set);
        var window = new NotchWindow(services);
        window.Show();
        await Wait(300);
        await test(window);
        window.Close();
        return true;
    }, default);

    private static async Task Wait(int milliseconds)
    {
        for (int i = 0; i < milliseconds; i += 15)
        {
            await Task.Delay(15);
            Dispatcher.UIThread.RunJobs();
            AvaloniaHeadlessPlatform.ForceRenderTimerTick();
        }
    }

    private static Point Middle(NotchWindow w) => new(w.Width / 2, 12);

    [Fact]
    public Task Hover_opens_and_leaving_closes() => Run(s => s.Trigger = NotchTrigger.Hover, async window =>
    {
        Assert.False(window.Controller.IsOpen);
        window.MouseMove(Middle(window));
        await Wait(1200);
        Assert.True(window.Controller.IsOpen);
        window.MouseMove(new Point(2, window.Height - 2));
        await Wait(1800);
        Assert.False(window.Controller.IsOpen);
    });

    /// <summary>Di X11 seluruh kotak jendela menangkap klik, jadi bagian kosong di sekitar notch harus dikecualikan.</summary>
    [Fact]
    public Task Only_the_painted_part_takes_clicks() => Run(s => s.Trigger = NotchTrigger.Hover, async window =>
    {
        Point beside = new(window.Width / 2 - 300, 12), below = new(window.Width / 2, 120);
        bool Takes(Point p) => ClickArea.Parts(window).Any(r => r.Contains(p));
        Assert.True(Takes(Middle(window)));
        Assert.False(Takes(beside));
        Assert.False(Takes(below));

        window.MouseMove(Middle(window));
        await Wait(1200);
        Assert.True(Takes(beside));
        Assert.True(Takes(below));
        Assert.False(Takes(new Point(2, 120)));

        window.MouseMove(new Point(2, window.Height - 2));
        await Wait(1800);
        Assert.False(Takes(beside));
        Assert.False(Takes(below));
    });

    [Fact]
    public Task Click_trigger_ignores_a_passing_mouse() => Run(s => s.Trigger = NotchTrigger.Click, async window =>
    {
        window.MouseMove(Middle(window));
        await Wait(900);
        Assert.False(window.Controller.IsOpen);
        window.MouseDown(Middle(window), MouseButton.Left);
        window.MouseUp(Middle(window), MouseButton.Left);
        await Wait(1000);
        Assert.True(window.Controller.IsOpen);
    });
}
