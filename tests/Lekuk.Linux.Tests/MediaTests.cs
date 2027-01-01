using System.Net;
using System.Net.Http.Headers;
using Lekuk.Platform;
using Tmds.DBus.Protocol;

namespace Lekuk.Linux.Tests;

public sealed class MediaTests : IDisposable
{
    private static readonly DateTimeOffset Now = new(2026, 12, 28, 10, 0, 0, TimeSpan.Zero);
    private readonly string _folder = Directory.CreateTempSubdirectory("lekuk-sampul-").FullName;
    public void Dispose() => Directory.Delete(_folder, true);

    private static MprisState? State(string service, string status, params (string Key, VariantValue Value)[] song)
    {
        var data = new Dict<string, VariantValue>();
        foreach (var (key, value) in song) data.Add(key, value);
        return MprisState.From(MprisPlayer.Prefix + service, new Dictionary<string, VariantValue>
        {
            ["PlaybackStatus"] = VariantValue.String(status), ["Metadata"] = data.AsVariantValue(), ["Position"] = VariantValue.Int64(30_000_000),
            ["Rate"] = VariantValue.Double(1), ["CanGoNext"] = VariantValue.Bool(false),
        }, Now);
    }

    [Fact]
    public void Reads_a_playing_song()
    {
        var state = State("spotify", "Playing", ("xesam:title", " Judul "), ("xesam:artist", VariantValue.Array(new[] { "A", "", "B" })), ("mpris:length", VariantValue.UInt64(200_000_000)), ("mpris:trackid", "/lagu/1"))!;
        var info = state.Info;
        Assert.Equal(("spotify", "Judul", "A, B"), (info.AppId, info.Title, info.Artist));
        Assert.Equal((TimeSpan.FromSeconds(200), TimeSpan.FromSeconds(30)), (info.Duration, info.Position));
        Assert.Equal(TimeSpan.FromSeconds(35), info.PositionNow(Now.AddSeconds(5)));
        Assert.True(info is { IsPlaying: true, CanSeek: true, CanNext: false, CanPrevious: true });
        Assert.Equal("/lagu/1", state.Track);
    }

    [Fact]
    public void Tolerates_values_of_the_wrong_type()
    {
        var info = State("aneh", "Paused", ("xesam:title", "X"), ("xesam:artist", VariantValue.Int32(4)), ("mpris:length", "panjang"), ("mpris:trackid", "bukan-jalur"))!.Info;
        Assert.Equal(("", TimeSpan.Zero, false), (info.Artist, info.Duration, info.CanSeek));
    }

    [Fact]
    public void Nothing_loaded_or_stopped_is_not_a_song()
    {
        Assert.Null(State("vlc", "Playing"));
        Assert.Null(State("vlc", "Stopped", ("xesam:title", "X")));
        Assert.Null(MprisState.From(MprisPlayer.Prefix + "kosong", new Dictionary<string, VariantValue>(), Now));
    }

    [Fact]
    public void Stays_with_the_same_player_until_another_one_plays()
    {
        MprisState a = State("a", "Paused", ("xesam:title", "X"))!, b = State("b", "Paused", ("xesam:title", "Y"))!, c = State("c", "Playing", ("xesam:title", "Z"))!;
        Assert.Same(b, MprisState.Pick([a, b], b.Service));
        Assert.Same(c, MprisState.Pick([a, b, c], b.Service));
        Assert.Null(MprisState.Pick([], b.Service));
    }

    private sealed class Server(string type, HttpStatusCode code = HttpStatusCode.OK) : HttpMessageHandler
    {
        public int Calls;
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancel)
        {
            Calls++;
            var content = new ByteArrayContent([1, 2, 3]);
            content.Headers.ContentType = new MediaTypeHeaderValue(type);
            return Task.FromResult(new HttpResponseMessage(code) { Content = content });
        }
    }

    [Fact]
    public async Task Cover_is_read_from_files_data_and_https_once()
    {
        string file = Path.Combine(_folder, "sampul.png");
        File.WriteAllBytes(file, [9, 8]);
        var server = new Server("image/jpeg");
        using var covers = new CoverReader(server);
        Assert.Equal([9, 8], await covers.ReadAsync(new Uri(file).AbsoluteUri));
        Assert.Equal([1, 2], await covers.ReadAsync("data:image/png;base64,AQI="));
        Assert.Equal([1, 2, 3], await covers.ReadAsync("https://contoh.test/a.jpg"));
        await covers.ReadAsync("https://contoh.test/a.jpg");
        Assert.Equal(1, server.Calls);
    }

    [Fact]
    public async Task Unsafe_or_broken_covers_are_refused()
    {
        string empty = Path.Combine(_folder, "kosong"), huge = Path.Combine(_folder, "besar");
        File.WriteAllBytes(empty, []);
        using (var big = File.Create(huge)) big.SetLength(CoverReader.Largest + 1L);
        var page = new Server("text/html");
        using var covers = new CoverReader(page);
        foreach (string? address in new[] { null, "", "bukan alamat", "http://contoh.test/a.jpg", "ftp://contoh.test/a", "data:image/png;base64,***", "data:text/html;base64,AQI=", new Uri(empty).AbsoluteUri, new Uri(huge).AbsoluteUri, new Uri(_folder).AbsoluteUri, new Uri(Path.Combine(_folder, "hilang")).AbsoluteUri })
            Assert.Null(await covers.ReadAsync(address));
        Assert.Equal(0, page.Calls);
        Assert.Null(await covers.ReadAsync("https://contoh.test/halaman"));
        using var missing = new CoverReader(new Server("image/png", HttpStatusCode.NotFound));
        Assert.Null(await missing.ReadAsync("https://contoh.test/a.png"));
    }
}
