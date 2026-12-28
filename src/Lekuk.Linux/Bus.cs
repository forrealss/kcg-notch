using System.Collections.Concurrent;
using Tmds.DBus.Protocol;

namespace Lekuk.Platform;

/// <summary>Panggilan D-Bus singkat. Layanan yang tidak ada menghasilkan null, bukan galat.</summary>
internal static class Bus
{
    internal const string Properties = "org.freedesktop.DBus.Properties";
    private static readonly ConcurrentDictionary<bool, Lazy<Task<DBusConnection?>>> Open = new();

    internal static Task<DBusConnection?> SessionAsync() => Get(false);
    internal static Task<DBusConnection?> SystemAsync() => Get(true);

    private static Task<DBusConnection?> Get(bool system) => Open.GetOrAdd(system, static which => new(() => Task.Run(async () =>
    {
        if (!OperatingSystem.IsLinux()) return null;
        try
        {
            if ((which ? DBusAddress.System : DBusAddress.Session) is not { } address) return null;
            var bus = new DBusConnection(address);
            await bus.ConnectAsync().AsTask().WaitAsync(TimeSpan.FromSeconds(5));
            return (DBusConnection?)bus;
        }
        catch (Exception ex) when (IsGone(ex)) { return null; }
    }))).Value;

    internal delegate void Body(ref MessageWriter writer);

    internal static async Task<T?> CallAsync<T>(DBusConnection? bus, string service, string path, string face, string member, string? signature, Body? body, MessageValueReader<T> read, int seconds = 5)
    {
        if (bus is null) return default;
        try { return await bus.CallMethodAsync(Message(bus, service, path, face, member, signature, body), read, null).WaitAsync(TimeSpan.FromSeconds(seconds)); }
        catch (Exception ex) when (IsGone(ex)) { return default; }
    }

    internal static async Task<bool> SendAsync(DBusConnection? bus, string service, string path, string face, string member, string? signature = null, Body? body = null, int seconds = 5)
    {
        if (bus is null) return false;
        try { await bus.CallMethodAsync(Message(bus, service, path, face, member, signature, body)).WaitAsync(TimeSpan.FromSeconds(seconds)); return true; }
        catch (Exception ex) when (IsGone(ex)) { return false; }
    }

    private static MessageBuffer Message(DBusConnection bus, string service, string path, string face, string member, string? signature, Body? body)
    {
        var writer = bus.GetMessageWriter();
        try
        {
            writer.WriteMethodCallHeader(service, path, face, member, signature);
            body?.Invoke(ref writer);
            return writer.CreateMessage();
        }
        finally { writer.Dispose(); }
    }

    internal static Task<VariantValue?> GetAsync(DBusConnection? bus, string service, string path, string face, string name) =>
        CallAsync<VariantValue?>(bus, service, path, Properties, "Get", "ss", (ref w) => { w.WriteString(face); w.WriteString(name); }, static (m, _) => m.GetBodyReader().ReadVariantValue());

    internal static Task<bool> SetAsync(DBusConnection? bus, string service, string path, string face, string name, VariantValue value) =>
        SendAsync(bus, service, path, Properties, "Set", "ssv", (ref w) => { w.WriteString(face); w.WriteString(name); w.WriteVariant(value); });

    /// <summary>Semua objek sebuah layanan beserta propertinya.</summary>
    internal static async Task<Dictionary<string, Dictionary<string, Dictionary<string, VariantValue>>>> ObjectsAsync(DBusConnection? bus, string service) =>
        await CallAsync(bus, service, "/", "org.freedesktop.DBus.ObjectManager", "GetManagedObjects", null, null, static (m, _) =>
        {
            var found = new Dictionary<string, Dictionary<string, Dictionary<string, VariantValue>>>();
            var reader = m.GetBodyReader();
            var objects = reader.ReadDictionaryStart();
            while (reader.HasNext(objects))
            {
                string path = reader.ReadObjectPathAsString();
                var faces = new Dictionary<string, Dictionary<string, VariantValue>>();
                var list = reader.ReadDictionaryStart();
                while (reader.HasNext(list)) { string face = reader.ReadString(); faces[face] = reader.ReadDictionaryOfStringToVariantValue(); }
                found[path] = faces;
            }
            return found;
        }) ?? [];

    internal static bool IsGone(Exception ex) => ex is DBusExceptionBase or InvalidOperationException or IOException or TimeoutException or OperationCanceledException or System.Net.Sockets.SocketException or FormatException;
}
