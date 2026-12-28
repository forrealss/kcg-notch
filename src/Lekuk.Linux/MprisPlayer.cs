using Lekuk.Core;
using Lekuk.Core.Media;
using Tmds.DBus.Protocol;

namespace Lekuk.Linux;

/// <summary>Mengikuti pemutar musik apa pun lewat MPRIS, standar kontrol media di desktop Linux.</summary>
public sealed class MprisPlayer : IMediaPlayer
{
    public const string Prefix = "org.mpris.MediaPlayer2.";
    private const string ObjectPath = "/org/mpris/MediaPlayer2", Player = "org.mpris.MediaPlayer2.Player", Properties = "org.freedesktop.DBus.Properties";
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(2);

    private readonly SemaphoreSlim _reading = new(1);
    private readonly CoverReader _covers = new();
    private DBusConnection? _bus;
    private string? _service, _track;
    private int _pending;
    private volatile bool _disposed;

    public event Action<MediaInfo?, byte[]?>? Changed;

    public async Task StartAsync()
    {
        if (DBusAddress.Session is not { } address) return; // sesi tanpa D-Bus, misalnya lewat SSH
        try
        {
            _bus = new DBusConnection(address);
            await _bus.ConnectAsync();
            await _bus.AddMatchAsync(new MatchRule { Type = MessageType.Signal, Interface = Properties, Member = "PropertiesChanged", Path = ObjectPath }, OnSignal, false);
            await _bus.AddMatchAsync(new MatchRule { Type = MessageType.Signal, Interface = Player, Member = "Seeked", Path = ObjectPath }, OnSignal, false);
            await _bus.AddMatchAsync(new MatchRule { Type = MessageType.Signal, Interface = "org.freedesktop.DBus", Member = "NameOwnerChanged", Arg0Namespace = Prefix.TrimEnd('.') }, OnSignal, false);
            Queue();
        }
        catch (Exception ex) when (IsGone(ex)) { }
    }

    public Task PlayPause() => Send("PlayPause");
    public Task Play() => Send("Play");
    public Task Pause() => Send("Pause");
    public Task Next() => Send("Next");
    public Task Previous() => Send("Previous");

    public async Task Seek(TimeSpan position)
    {
        if (_bus is not { } bus || _service is not { } service || _track is not { } track) return;
        try { await bus.CallMethodAsync(Message()).WaitAsync(Patience); }
        catch (Exception ex) when (IsGone(ex)) { }
        Queue();

        MessageBuffer Message()
        {
            using var w = bus.GetMessageWriter();
            w.WriteMethodCallHeader(service, ObjectPath, Player, "SetPosition", "ox");
            w.WriteObjectPath(track);
            w.WriteInt64((long)position.TotalMicroseconds);
            return w.CreateMessage();
        }
    }

    private async Task Send(string command)
    {
        if (_bus is not { } bus || _service is not { } service) return;
        try { await bus.CallMethodAsync(Message()).WaitAsync(Patience); }
        catch (Exception ex) when (IsGone(ex)) { }
        Queue();

        MessageBuffer Message()
        {
            using var w = bus.GetMessageWriter();
            w.WriteMethodCallHeader(service, ObjectPath, Player, command);
            return w.CreateMessage();
        }
    }

    private void OnSignal(Notification signal) { if (!signal.IsCompletion) Queue(); }

    // Satu pergantian lagu memicu banyak sinyal; cukup dibaca sekali setelah reda.
    private void Queue()
    {
        if (_disposed || Interlocked.Exchange(ref _pending, 1) == 1) return;
        _ = Task.Run(async () =>
        {
            await Task.Delay(60);
            await _reading.WaitAsync();
            Interlocked.Exchange(ref _pending, 0);
            try { if (!_disposed) await ReadAsync(); }
            finally { _reading.Release(); }
        });
    }

    private async Task ReadAsync()
    {
        if (_bus is not { } bus) return;
        MediaInfo? info = null;
        byte[]? cover = null;
        try
        {
            var names = (await bus.ListServicesAsync()).Where(IsPlayer).ToArray();
            var players = (await Task.WhenAll(names.Select(n => DescribeAsync(bus, n)))).OfType<MprisState>().ToArray();
            var chosen = MprisState.Pick(players, _service);
            (_service, _track, info) = (chosen?.Service, chosen?.Track, chosen?.Info);
            cover = await _covers.ReadAsync(chosen?.Art);
        }
        catch (Exception ex) when (IsGone(ex)) { }
        if (!_disposed) Changed?.Invoke(info, cover);
    }

    // playerctld hanya mengulang pemutar lain, jadi lagunya akan terhitung dua kali.
    private static bool IsPlayer(string name) => name.StartsWith(Prefix, StringComparison.Ordinal) && name != Prefix + "playerctld";

    /// <summary>Pemutar yang macet atau baru saja ditutup dilewati, tanpa menahan yang lain.</summary>
    private static async Task<MprisState?> DescribeAsync(DBusConnection bus, string service)
    {
        try
        {
            var values = await bus.CallMethodAsync(Message(), static (Message m, object? _) => m.GetBodyReader().ReadDictionaryOfStringToVariantValue(), null).WaitAsync(Patience);
            return MprisState.From(service, values, DateTimeOffset.Now);
        }
        catch (Exception ex) when (IsGone(ex)) { return null; }

        MessageBuffer Message()
        {
            using var w = bus.GetMessageWriter();
            w.WriteMethodCallHeader(service, ObjectPath, Properties, "GetAll", "s");
            w.WriteString(Player);
            return w.CreateMessage();
        }
    }

    private static bool IsGone(Exception ex) => ex is DBusExceptionBase or InvalidOperationException or IOException or TimeoutException or OperationCanceledException or System.Net.Sockets.SocketException;

    public void Dispose()
    {
        _disposed = true;
        _bus?.Dispose();
        _covers.Dispose();
    }
}
