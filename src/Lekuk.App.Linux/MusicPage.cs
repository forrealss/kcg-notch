using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Lekuk.Core;
using Lekuk.Core.Media;

namespace Lekuk.App.Linux;

public sealed class MusicPage : Panel
{
    private readonly IMediaPlayer _player;
    private readonly Grid _song = new() { ColumnDefinitions = new("Auto,*"), VerticalAlignment = VerticalAlignment.Center };
    private readonly TextBlock _none, _title, _artist, _source, _at, _length;
    private readonly Border _cover = new() { Width = 116, Height = 116, CornerRadius = new CornerRadius(16), Margin = new Thickness(0, 0, 22, 0) };
    private readonly PathIcon _note = Icons.Make(Icons.Music, 34);
    private readonly Button _previous, _toggle, _next;
    private readonly Slider _seek = new() { Minimum = 0, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(10, 0) };
    private readonly Palette _palette;
    private MediaInfo? _media;
    private (TimeSpan Position, DateTimeOffset At)? _wanted;
    private bool _writing, _held;

    public MusicPage(IMediaPlayer player, Palette palette)
    {
        (_player, _palette) = (player, palette);
        _none = Make.Text(15, palette.Dim);
        _none.Text = T("Belum ada musik yang diputar");
        _none.HorizontalAlignment = HorizontalAlignment.Center;
        (_title, _artist, _source, _at, _length) = (Make.Text(18, palette.Text, FontWeight.SemiBold), Make.Text(14, palette.Dim), Make.Text(12, palette.Dim), Make.Text(12, palette.Dim), Make.Text(12, palette.Dim));
        _note.Foreground = palette.Dim;
        _cover.Child = _note;

        _previous = Make.IconButton(Icons.Previous, T("Lagu sebelumnya"), palette.Text);
        _toggle = Make.IconButton(Icons.Play, T("Putar"), palette.Text, 22);
        _next = Make.IconButton(Icons.Next, T("Lagu berikutnya"), palette.Text);
        _previous.Click += (_, _) => _player.Previous();
        _toggle.Click += (_, _) => _player.PlayPause();
        _next.Click += (_, _) => _player.Next();

        AutomationProperties.SetName(_seek, T("Posisi lagu"));
        // Selama digeser posisinya belum dikirim, supaya pemutarnya tidak melompat-lompat.
        _seek.AddHandler(PointerPressedEvent, (_, _) => _held = true, RoutingStrategies.Tunnel);
        _seek.AddHandler(PointerReleasedEvent, (_, _) => { if (_held) { _held = false; Seek(); } }, RoutingStrategies.Bubble, true);
        _seek.AddHandler(PointerCaptureLostEvent, (_, _) => _held = false, RoutingStrategies.Bubble, true);
        _seek.ValueChanged += (_, _) => { if (!_writing && !_held) Seek(); };

        var buttons = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, Margin = new Thickness(-9, 4, 0, 0), Children = { _previous, _toggle, _next, _source } };
        _source.Margin = new Thickness(10, 0, 0, 0);
        var line = new Grid { ColumnDefinitions = new("Auto,*,Auto"), Height = 48, Margin = new Thickness(0, -9, 0, -13), Children = { _at, _seek, _length } };
        Grid.SetColumn(_seek, 1);
        Grid.SetColumn(_length, 2);
        var side = new StackPanel { Spacing = 2, VerticalAlignment = VerticalAlignment.Center, Children = { _title, _artist, buttons, line } };
        Grid.SetColumn(side, 1);
        _song.Children.AddRange([_cover, side]);
        Children.AddRange([_none, _song]);
        Update(null, null);
    }

    public void Update(MediaInfo? media, Bitmap? cover)
    {
        if (media?.TrackKey != _media?.TrackKey || DateTimeOffset.Now - _wanted?.At > TimeSpan.FromSeconds(10)) _wanted = null;
        _media = _wanted is { } w ? media?.AfterSeek(w.Position, w.At) : media;
        (_none.IsVisible, _song.IsVisible) = (media is null, media is not null);
        if (media is null) return;
        (_title.Text, _artist.Text, _source.Text) = (media.Title, media.Artist, MediaInfo.AppName(media.AppId));
        _artist.IsVisible = media.Artist.Length > 0;
        _cover.Background = cover is null ? _palette.Soft : new ImageBrush(cover) { Stretch = Stretch.UniformToFill };
        _note.IsVisible = cover is null;
        ((PathIcon)_toggle.Content!).Data = Geometry.Parse(media.IsPlaying ? Icons.Pause : Icons.Play);
        Make.Name(_toggle, media.IsPlaying ? T("Jeda") : T("Putar"));
        (_previous.IsEnabled, _next.IsEnabled, _seek.IsEnabled) = (media.CanPrevious, media.CanNext, media.CanSeek);
        Refresh();
    }

    /// <summary>Memajukan posisi lagu; dipanggil tiap detik selama halamannya terlihat.</summary>
    public void Refresh()
    {
        if (_media is not { } media) return;
        var now = media.PositionNow(DateTimeOffset.Now);
        _length.Text = media.Duration > TimeSpan.Zero ? Clock(media.Duration) : "";
        _at.Text = Clock(_held ? TimeSpan.FromSeconds(_seek.Value) : now);
        if (_held) return;
        _writing = true;
        _seek.Maximum = Math.Max(1, media.Duration.TotalSeconds);
        _seek.Value = now.TotalSeconds;
        _writing = false;
    }

    private void Seek()
    {
        if (_media is not { CanSeek: true } media) return;
        var to = TimeSpan.FromSeconds(_seek.Value);
        _wanted = (to, DateTimeOffset.Now);
        _media = media.AfterSeek(to, _wanted.Value.At);
        _ = _player.Seek(to);
    }

    private static string Clock(TimeSpan time) => time.ToString(time.TotalHours >= 1 ? @"h\:mm\:ss" : @"m\:ss", Culture);
}
