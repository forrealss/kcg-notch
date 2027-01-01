using System.Windows.Input;
using System.Windows.Media.Animation;
using Avalonia.Interactivity;
using Lekuk.Platform;

namespace System.Windows
{
    /// <summary>Pembanding untuk pewaris Freezable; Avalonia tidak membekukan objek.</summary>
    public abstract class Freezable : AvaloniaObject;
}

namespace System.Windows.Media.Animation
{
    public abstract class Animatable : Freezable
    {
        public void BeginAnimation(AvaloniaProperty property, AnimationTimeline? move) => Clock.Begin(this, property, move);
        protected abstract Freezable CreateInstanceCore();
    }
}

namespace System.Windows.Automation
{
    /// <summary>Kolom yang dipakai aplikasi lain tidak bisa ditanyakan seragam di Linux, jadi jawabannya selalu kosong.</summary>
    public sealed class AutomationElement
    {
        public static readonly object IsPasswordProperty = new();
        public static AutomationElement? FocusedElement => null;
        public object? GetCurrentPropertyValue(object property) => null;
    }

    public enum AutomationNotificationKind { Other }
    public enum AutomationNotificationProcessing { ImportantMostRecent }
}

namespace System.Windows.Automation.Peers
{
    public class FrameworkElementAutomationPeer(Avalonia.Controls.Control owner) : Avalonia.Automation.Peers.ControlAutomationPeer(owner);
    public static class UIElementAutomationPeer { public static AutomationPeer? FromElement(Avalonia.Controls.Control c) => Avalonia.Automation.Peers.ControlAutomationPeer.FromElement(c); }
}

namespace System.Windows.Input
{
    public sealed class StagedInput(object input) { public object Input => input; }
    public sealed class ProcessInputEventArgs(object input) : EventArgs { public StagedInput StagingItem { get; } = new(input); }
    public delegate void ProcessInputEventHandler(object sender, ProcessInputEventArgs e);
}

namespace System.Windows.Controls.Primitives
{
    public delegate void DragStartedEventHandler(object? sender, Avalonia.Input.VectorEventArgs e);
    public delegate void DragCompletedEventHandler(object? sender, Avalonia.Input.VectorEventArgs e);
    public delegate void DragDeltaEventHandler(object? sender, Avalonia.Input.VectorEventArgs e);
}

namespace System.Windows.Threading { public static class DispatcherPriority { public static Avalonia.Threading.DispatcherPriority Loaded => Avalonia.Threading.DispatcherPriority.Loaded; } public class DispatcherTimer : Avalonia.Threading.DispatcherTimer { public DispatcherTimer() { } public DispatcherTimer(Avalonia.Threading.DispatcherPriority p) : base(p) { } } }
namespace System.Windows.Media.Effects { internal static class Kosong; }

namespace System.Windows.Controls
{
    public enum MediaState { Manual, Play, Close }

    public readonly struct Duration(TimeSpan? time)
    {
        public bool HasTimeSpan => time is not null;
        public TimeSpan TimeSpan => time ?? default;
    }

    /// <summary>Pemutar untuk pratinjau berkas. Suaranya diputar program di desktop; gambar bergerak belum bisa ditampilkan di dalam jendelanya.</summary>
    public sealed class MediaElement : Avalonia.Controls.Control
    {
        private SoundOutput? _playing;
        private DateTime _from;
        private TimeSpan _at;
        private TimeSpan? _length;
        private bool _opened, _failed;

        public MediaState LoadedBehavior { get; set; }
        public MediaState UnloadedBehavior { get; set; }
        public bool ScrubbingEnabled { get; set; }
        public Uri? Source { get; set; }
        public double Volume { get; set; } = 1;
        public int NaturalVideoWidth => 0;
        public int NaturalVideoHeight => 0;
        public Duration NaturalDuration => new(_length);
        public event EventHandler<RoutedEventArgs>? MediaOpened, MediaEnded, MediaFailed;

        public TimeSpan Position
        {
            get => _playing is null ? _at : _at + (DateTime.UtcNow - _from);
            set
            {
                bool playing = _playing is not null;
                Pause();
                _at = value;
                if (playing) Play();
            }
        }

        public async void Play()
        {
            if (Source is null || _failed) return;
            string path = Source.LocalPath;
            if (!_opened)
            {
                _opened = true;
                if (Lekuk.Core.Desk.Previews.IsVideo(path)) { await Task.Yield(); Fail(); return; }
                _length = await Task.Run(() => SoundOutput.LengthOf(path));
                MediaOpened?.Invoke(this, new(null, this));
            }
            Pause();
            SoundOutput? mine = null;
            mine = SoundOutput.PlayFile(path, Volume, () => Dispatcher.UIThread.Post(() => { if (_playing != mine || mine is null) return; _playing = null; _at = _length ?? default; MediaEnded?.Invoke(this, new(null, this)); }), _at);
            (_playing, _from) = (mine, DateTime.UtcNow);
            if (mine is null) Fail();
        }

        private void Fail() { _failed = true; MediaFailed?.Invoke(this, new(null, this)); }

        public void Pause()
        {
            if (_playing is null) return;
            _at = Position;
            var old = _playing;
            _playing = null;
            old.Dispose();
        }

        public void Stop() { Pause(); _at = default; }
        public void Close() => Stop();
    }
}

namespace System.Windows.Controls.Primitives { public class UniformGrid : Avalonia.Controls.Primitives.UniformGrid; }
