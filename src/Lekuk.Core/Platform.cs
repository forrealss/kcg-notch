using Lekuk.Core.Media;

namespace Lekuk.Core;

// Yang harus disediakan setiap sistem operasi. Isinya ada di Lekuk.Windows dan Lekuk.Linux; Core sendiri tidak memanggil sistem.

/// <param name="Percent">Null bila perangkat tidak punya baterai.</param>
public readonly record struct PowerState(int? Percent, bool PluggedIn, bool BatterySaver, TimeSpan? Remaining = null);

public readonly record struct MemoryState(int Percent, double UsedGB, double TotalGB);

/// <summary>Pemutar musik apa pun yang sedang dipakai di komputer ini.</summary>
public interface IMediaPlayer : IDisposable
{
    /// <summary>Dipanggil dari thread latar. Media null berarti tidak ada pemutar.</summary>
    event Action<MediaInfo?, byte[]?>? Changed;

    Task StartAsync();
    Task PlayPause();
    Task Play();
    Task Pause();
    Task Next();
    Task Previous();
    Task Seek(TimeSpan position);
}
