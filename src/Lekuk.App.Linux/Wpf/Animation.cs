using System.Diagnostics;
using Avalonia.Data;

namespace System.Windows.Media.Animation
{
    public interface IEasingFunction { double Ease(double t); }
    public enum EasingMode { EaseIn, EaseOut, EaseInOut }
    public enum FillBehavior { HoldEnd, Stop }
    public readonly record struct RepeatBehavior(double Count) { public static RepeatBehavior Forever => new(double.PositiveInfinity); }

    public abstract class EasingFunctionBase : IEasingFunction
    {
        public EasingMode EasingMode { get; set; } = EasingMode.EaseOut;
        protected abstract double In(double t);
        public double Ease(double t) => EasingMode switch { EasingMode.EaseIn => In(t), EasingMode.EaseOut => 1 - In(1 - t), _ => t < 0.5 ? In(t * 2) / 2 : 1 - In((1 - t) * 2) / 2 };
    }
    public sealed class QuadraticEase : EasingFunctionBase { protected override double In(double t) => t * t; }
    public sealed class CubicEase : EasingFunctionBase { protected override double In(double t) => t * t * t; }
    public sealed class QuinticEase : EasingFunctionBase { protected override double In(double t) => t * t * t * t * t; }
    public sealed class SineEase : EasingFunctionBase { protected override double In(double t) => 1 - Math.Sin(Math.PI / 2 * (1 - t)); }
    public sealed class BackEase : EasingFunctionBase { public double Amplitude { get; set; } = 1; protected override double In(double t) => t * t * t - t * Amplitude * Math.Sin(Math.PI * t); }

    /// <summary>Gerak satu properti. Nilainya ditahan di akhir, sama seperti di WPF, sampai diganti atau dihentikan.</summary>
    public abstract class AnimationTimeline
    {
        public TimeSpan Duration { get; set; } = TimeSpan.FromSeconds(1);
        public TimeSpan? BeginTime { get; set; }
        public bool AutoReverse { get; set; }
        public RepeatBehavior RepeatBehavior { get; set; } = new(1);
        public FillBehavior FillBehavior { get; set; }
        public IEasingFunction? EasingFunction { get; set; }
        internal int Fps { get; set; } = 60;
        public event EventHandler? Completed;
        internal void Finish() => Completed?.Invoke(this, EventArgs.Empty);
        internal abstract object At(object now, double share);
        public void Freeze() { }
    }

    public abstract class Move<T> : AnimationTimeline where T : struct
    {
        public T? From { get; set; }
        public T? To { get; set; }
        internal sealed override object At(object now, double share) => Between(From ?? (T)now, To ?? (T)now, share);
        protected abstract T Between(T a, T b, double share);
        protected static double Lerp(double a, double b, double s) => a + (b - a) * s;
    }

    public sealed class DoubleAnimation : Move<double>
    {
        public DoubleAnimation() { }
        public DoubleAnimation(double to, TimeSpan duration) => (To, Duration) = (to, duration);
        public DoubleAnimation(double from, double to, TimeSpan duration) => (From, To, Duration) = (from, to, duration);
        protected override double Between(double a, double b, double s) => Lerp(double.IsNaN(a) ? 0 : a, b, s);
    }

    public sealed class ColorAnimation : Move<Color>
    {
        public ColorAnimation() { }
        public ColorAnimation(Color to, TimeSpan duration) => (To, Duration) = (to, duration);
        protected override Color Between(Color a, Color b, double s)
        {
            byte Mix(byte x, byte y) => (byte)Math.Clamp(Math.Round(Lerp(x, y, s)), 0, 255);
            return Color.FromArgb(Mix(a.A, b.A), Mix(a.R, b.R), Mix(a.G, b.G), Mix(a.B, b.B));
        }
    }

    public sealed class RectAnimation : Move<Rect>
    {
        public RectAnimation() { }
        public RectAnimation(Rect to, TimeSpan duration) => (To, Duration) = (to, duration);
        protected override Rect Between(Rect a, Rect b, double s) => new(Lerp(a.X, b.X, s), Lerp(a.Y, b.Y, s), Lerp(a.Width, b.Width, s), Lerp(a.Height, b.Height, s));
    }

    public static class Timeline { public static void SetDesiredFrameRate(AnimationTimeline move, int? fps) => move.Fps = fps ?? 60; }

    /// <summary>Penggerak semua animasi. Berhenti total saat tidak ada yang bergerak.</summary>
    internal static class Clock
    {
        private sealed class Job(AvaloniaObject target, AvaloniaProperty property, AnimationTimeline move, object from)
        {
            public readonly AvaloniaObject Target = target;
            public readonly AvaloniaProperty Property = property;
            public readonly AnimationTimeline Move = move;
            public readonly object From = from;
            public readonly long Start = Stopwatch.GetTimestamp();
            public long Shown;
        }

        private static readonly Dictionary<(AvaloniaObject, AvaloniaProperty), Job> Jobs = new(Pair.Instance);
        private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<AvaloniaObject, Dictionary<AvaloniaProperty, IDisposable>> Held = [];
        private static bool _waiting;

        /// <summary>Kunci menurut objeknya sendiri; sebagian objek Avalonia menyamakan diri menurut isinya.</summary>
        private sealed class Pair : IEqualityComparer<(AvaloniaObject, AvaloniaProperty)>
        {
            public static readonly Pair Instance = new();
            public bool Equals((AvaloniaObject, AvaloniaProperty) a, (AvaloniaObject, AvaloniaProperty) b) => ReferenceEquals(a.Item1, b.Item1) && ReferenceEquals(a.Item2, b.Item2);
            public int GetHashCode((AvaloniaObject, AvaloniaProperty) k) => HashCode.Combine(System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(k.Item1), k.Item2);
        }

        internal static void Begin(AvaloniaObject target, AvaloniaProperty property, AnimationTimeline? move)
        {
            var key = (target, property);
            object now = target.GetValue(property)!;
            Jobs.Remove(key);
            if (move is null) { Release(target, property); return; }
            var job = new Job(target, property, move, now);
            Jobs[key] = job;
            if (Step(job, 0)) { Jobs.Remove(key); move.Finish(); return; }
            Wait();
        }

        private static void Hold(AvaloniaObject target, AvaloniaProperty property, object value)
        {
            var list = Held.GetValue(target, _ => []);
            var before = list.GetValueOrDefault(property);
            if (target.SetValue(property, value, BindingPriority.Animation) is { } entry) list[property] = entry;
            before?.Dispose();
        }

        private static void Release(AvaloniaObject target, AvaloniaProperty property)
        {
            if (Held.TryGetValue(target, out var list) && list.Remove(property, out var entry)) entry.Dispose();
        }

        /// <returns>Geraknya selesai.</returns>
        private static bool Step(Job job, double elapsed)
        {
            var move = job.Move;
            double after = elapsed - (move.BeginTime?.TotalMilliseconds ?? 0), length = move.Duration.TotalMilliseconds, whole = move.AutoReverse ? length * 2 : length;
            if (after < 0) return false;
            bool done = length <= 0 || after >= whole * move.RepeatBehavior.Count;
            double share = done ? move.AutoReverse ? 0 : 1 : after % whole / length;
            if (share > 1) share = 2 - share;
            if (done && move.FillBehavior == FillBehavior.Stop) Release(job.Target, job.Property);
            else Hold(job.Target, job.Property, move.At(job.From, move.EasingFunction?.Ease(share) ?? share));
            return done;
        }

        private static void Wait()
        {
            if (_waiting) return;
            _waiting = true;
            // Mengikuti layar bila ada jendela yang tampil; selain itu cukup pewaktu biasa.
            if (Application.Current?.Windows.FirstOrDefault(w => w.IsVisible) is { } window) window.RequestAnimationFrame(_ => Tick());
            else DispatcherTimer.RunOnce(Tick, TimeSpan.FromMilliseconds(16), DispatcherPriority.Render);
        }

        private static void Tick()
        {
            _waiting = false;
            long now = Stopwatch.GetTimestamp();
            foreach (var (key, job) in Jobs.ToList())
            {
                if (!Jobs.TryGetValue(key, out var still) || still != job) continue; // dihentikan oleh gerak lain di putaran yang sama
                double elapsed = Stopwatch.GetElapsedTime(job.Start, now).TotalMilliseconds;
                if (Stopwatch.GetElapsedTime(job.Shown, now).TotalMilliseconds < 1000.0 / job.Move.Fps - 4 && elapsed < job.Move.Duration.TotalMilliseconds) continue;
                job.Shown = now;
                if (!Step(job, elapsed)) continue;
                Jobs.Remove(key);
                job.Move.Finish();
            }
            CompositionTarget.Raise();
            if (Jobs.Count > 0 || CompositionTarget.IsWatched) Wait();
        }

        internal static void Wake() => Wait();

        /// <summary>Menyelesaikan semua gerak sekarang juga, untuk pemeriksa tampilan.</summary>
        internal static void Finish()
        {
            for (int i = 0; i < 20 && Jobs.Values.Any(j => !double.IsInfinity(j.Move.RepeatBehavior.Count)); i++)
                foreach (var (key, job) in Jobs.Where(j => !double.IsInfinity(j.Value.Move.RepeatBehavior.Count)).ToList())
                {
                    if (!Jobs.Remove(key)) continue;
                    Step(job, 1e9);
                    job.Move.Finish();
                }
        }
    }
}

namespace System.Windows.Media
{
    /// <summary>Dipanggil sekali per frame selama ada yang mendengarkan.</summary>
    public static class CompositionTarget
    {
        private static EventHandler? _rendering;
        internal static bool IsWatched => _rendering is not null;
        public static event EventHandler? Rendering { add { _rendering += value; Animation.Clock.Wake(); } remove => _rendering -= value; }
        internal static void Raise() => _rendering?.Invoke(null, new RenderingEventArgs(System.Diagnostics.Stopwatch.GetElapsedTime(0)));
    }
}
