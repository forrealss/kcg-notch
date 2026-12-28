using Lekuk.Core.Media;
using Tmds.DBus.Protocol;

namespace Lekuk.Linux;

/// <summary>Keadaan satu pemutar MPRIS. Setiap pemutar mengisi datanya dengan caranya sendiri, jadi tipe yang meleset diabaikan.</summary>
/// <param name="Track">Penanda lagu untuk menggeser posisi, atau null bila tidak ada.</param>
/// <param name="Art">Alamat sampul seperti yang ditulis pemutarnya; belum diperiksa.</param>
public sealed record MprisState(string Service, MediaInfo Info, string? Track, string? Art)
{
    private const int LongestText = 500;

    /// <returns>Null bila pemutarnya terbuka tetapi tidak memuat lagu.</returns>
    public static MprisState? From(string service, IReadOnlyDictionary<string, VariantValue> values, DateTimeOffset now)
    {
        var song = Get("Metadata") is { Type: VariantValueType.Dictionary } data ? data.GetDictionary<string, VariantValue>() : [];
        string title = Text(Song("xesam:title"));
        if (title.Length == 0 || Text(Get("PlaybackStatus")) == "Stopped") return null;

        string? track = Song("mpris:trackid") switch
        {
            { Type: VariantValueType.ObjectPath } path => path.GetObjectPathAsString(),
            { Type: VariantValueType.String } text when text.GetString().StartsWith('/') => text.GetString(),
            _ => null,
        };
        var length = Micro(Song("mpris:length"));
        bool control = Flag("CanControl");
        var info = new MediaInfo(service[MprisPlayer.Prefix.Length..], title, Text(Song("xesam:artist")), Text(Song("xesam:album")))
        {
            IsPlaying = Text(Get("PlaybackStatus")) == "Playing",
            CanSeek = control && Flag("CanSeek") && track is not null && length > TimeSpan.Zero,
            CanNext = control && Flag("CanGoNext"),
            CanPrevious = control && Flag("CanGoPrevious"),
            Duration = length,
            Position = Micro(Get("Position")),
            PositionAt = now,
            Rate = Get("Rate") is { Type: VariantValueType.Double } rate && rate.GetDouble() is > 0 and var speed ? speed : 1,
        };
        return new(service, info, track, Song("mpris:artUrl") is { Type: VariantValueType.String } art ? art.GetString() : null);

        VariantValue Get(string name) => Unwrap(values.GetValueOrDefault(name));
        VariantValue Song(string name) => Unwrap(song.GetValueOrDefault(name));
        bool Flag(string name) => Get(name) is not { Type: VariantValueType.Bool } flag || flag.GetBool();
    }

    /// <summary>Tetap pada pemutar yang sama selama bisa. Kalau tidak, menjeda lagu lalu menekan putar bisa mengenai aplikasi lain.</summary>
    public static MprisState? Pick(IReadOnlyCollection<MprisState> players, string? followed) =>
        players.OrderByDescending(p => p.Info.IsPlaying).ThenByDescending(p => p.Service == followed).ThenBy(p => p.Service, StringComparer.Ordinal).FirstOrDefault();

    private static VariantValue Unwrap(VariantValue value) => value.Type == VariantValueType.Variant ? value.GetVariantValue() : value;

    private static string Text(VariantValue value)
    {
        string text = value.Type switch
        {
            VariantValueType.String => value.GetString(),
            VariantValueType.Array when value.ItemType == VariantValueType.String => string.Join(", ", value.GetArray<string>().Where(a => !string.IsNullOrWhiteSpace(a))),
            _ => "",
        };
        return (text.Length > LongestText ? text[..LongestText] : text).Trim();
    }

    private static TimeSpan Micro(VariantValue value)
    {
        double micro = value.Type switch
        {
            VariantValueType.Int64 => value.GetInt64(),
            VariantValueType.UInt64 => value.GetUInt64(),
            VariantValueType.Int32 => value.GetInt32(),
            VariantValueType.UInt32 => value.GetUInt32(),
            VariantValueType.Double => value.GetDouble(),
            _ => 0,
        };
        // Siaran langsung sering melaporkan panjang yang mustahil.
        return micro is > 0 and < 1e12 ? TimeSpan.FromMicroseconds(micro) : TimeSpan.Zero;
    }
}
