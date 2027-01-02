using Tmds.DBus.Protocol;

namespace Lekuk.Platform;

/// <summary>
/// Panel atas GNOME. Hanya GNOME Shell sendiri yang bisa menyembunyikannya, jadi permintaannya dikirim ke ekstensi kcgnotch-panel
/// (installer/linux/gnome). Ekstensi itu mengembalikan panelnya sendiri begitu sambungan D-Bus program ini putus.
/// </summary>
public sealed class TopPanel : IDisposable
{
    private const string Shell = "org.gnome.Shell", Place = "/org/kcgnotch/Panel", Face = "org.kcgnotch.Panel";
    private readonly SemaphoreSlim _turn = new(1, 1);
    private IDisposable? _watch, _pointer;
    private volatile bool _want, _closed;
    private bool _asked;
    private double _share;

    public static bool IsGnome { get; } = HasShell(Environment.GetEnvironmentVariable("XDG_CURRENT_DESKTOP"));

    /// <summary>Budgie dan GNOME Flashback juga menyebut GNOME, tetapi tidak memakai GNOME Shell.</summary>
    internal static bool HasShell(string? desktops) => (desktops ?? "").Split(':') is var names && names.Contains("GNOME", StringComparer.OrdinalIgnoreCase) &&
        !names.Any(n => n.StartsWith("Budgie", StringComparison.OrdinalIgnoreCase) || n.StartsWith("GNOME-Flashback", StringComparison.OrdinalIgnoreCase));

    /// <summary>Ekstensinya terpasang dan menjawab.</summary>
    public static bool IsReady { get; private set; }

    /// <summary>Panelnya baru saja hilang atau kembali, jadi notch dan bar perlu dipindahkan. Dipanggil dari thread latar.</summary>
    public event Action? Changed;

    public async Task StartAsync()
    {
        if (!IsGnome || await Bus.SessionAsync() is not { } bus) return;
        try
        {
            // Ekstensi bisa dinyalakan atau dimatikan kapan saja, juga dimuat ulang oleh GNOME.
            _watch = await bus.AddMatchAsync(new MatchRule { Type = MessageType.Signal, Sender = Shell, Path = Place, Interface = Face, Member = "Ready" }, static (m, _) => { var r = m.GetBodyReader(); _ = r.ReadBool(); return r.ReadDouble(); },
                (Notification<double> n) => { if (!n.HasValue) return; Volatile.Write(ref _share, n.Value); _ = ApplyAsync(); }, false);
            _pointer = await bus.AddMatchAsync(new MatchRule { Type = MessageType.Signal, Sender = Shell, Path = Place, Interface = Face, Member = "Pointer" }, static (m, _) => { var r = m.GetBodyReader(); return (r.ReadBool(), r.ReadDouble(), r.ReadDouble()); },
                static (Notification<(bool Near, double X, double Y)> n) => { if (n.HasValue) DisplayInfo.PointAt(n.Value.Near, n.Value.X, n.Value.Y); }, false);
        }
        catch (Exception ex) when (Bus.IsGone(ex)) { }
        await ApplyAsync();
    }

    public void Want(bool hide)
    {
        if (_want == hide) return;
        _want = hide;
        _ = ApplyAsync();
    }

    private async Task ApplyAsync()
    {
        if (!IsGnome || _closed || await Bus.SessionAsync() is not { } bus) return;
        await _turn.WaitAsync();
        try
        {
            bool? hidden;
            if (_want)
            {
                _asked = true; // juga bila jawabannya terlambat: permintaannya tetap bisa sampai
                hidden = await Bus.CallAsync<bool?>(bus, Shell, Place, Face, "Hide", null, null, static (m, _) => m.GetBodyReader().ReadBool());
            }
            else
            {
                if (_asked && await Bus.CallAsync<double?>(bus, Shell, Place, Face, "Show", null, null, static (m, _) => m.GetBodyReader().ReadDouble()) is { } share) { _asked = false; Volatile.Write(ref _share, share); }
                hidden = (await Bus.GetAsync(bus, Shell, Place, Face, "Hidden"))?.GetBool();
            }
            IsReady = hidden is not null;
            if (_closed || DisplayInfo.IsPanelHidden == (hidden == true)) return;
            DisplayInfo.HidePanel(hidden == true, Volatile.Read(ref _share));
        }
        finally { _turn.Release(); }
        Changed?.Invoke();
    }

    public void Dispose()
    {
        _closed = true;
        _watch?.Dispose();
        _pointer?.Dispose();
    }
}
