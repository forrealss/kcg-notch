using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Lekuk.Core;
using Lekuk.Core.Media;

namespace Lekuk.App.Linux;

/// <summary>Isi notch saat tertutup: tiga slot pilihan pengguna, dengan lagu yang diputar di tengah.</summary>
public sealed class IdleBar : Panel
{
    private const double Least = 204, Side = 16, LongestTitle = 180;
    private readonly Palette _palette;
    private readonly AppSettings _settings;
    private readonly TextBlock _left, _center, _right;
    private readonly PathIcon _bolt = Icons.Make(Icons.Bolt, 11), _note = Icons.Make(Icons.Music, 13);
    private readonly Border _cover = new() { Width = 18, Height = 18, CornerRadius = new CornerRadius(5), VerticalAlignment = VerticalAlignment.Center };
    private readonly StackPanel _leftPart, _centerPart, _rightPart;
    private IImage? _shown;

    public IdleBar(AppSettings settings, Palette palette)
    {
        (_settings, _palette) = (settings, palette);
        (_left, _center, _right) = (Make.Text(13, palette.Text, FontWeight.SemiBold), Make.Text(13, palette.Text), Make.Text(13, palette.Text, FontWeight.SemiBold));
        _center.MaxWidth = LongestTitle;
        _bolt.Foreground = _note.Foreground = palette.AccentText;
        _leftPart = Row(_left);
        _centerPart = Row(_cover, _note, _center);
        _rightPart = Row(_bolt, _right);
        Children.AddRange([_leftPart, _centerPart, _rightPart]);

        static StackPanel Row(params Control[] parts)
        {
            var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, VerticalAlignment = VerticalAlignment.Center };
            row.Children.AddRange(parts);
            return row;
        }
    }

    /// <summary>Yang sedang tertulis, dari kiri ke kanan.</summary>
    internal string Summary => $"{_left.Text}|{(_centerPart.IsVisible ? _center.Text : "")}|{_right.Text}";

    public void Update(DateTime now, SystemSnapshot system, PowerState power, MediaInfo? media, Bitmap? cover)
    {
        bool playing = _settings.ShowMusicInBar && media is { IsPlaying: true };
        _left.Text = IdleText.Format(_settings.LeftSlot, now, system);
        _right.Text = IdleText.Format(_settings.RightSlot, now, system);
        _center.Text = playing ? media!.Title : IdleText.Format(_settings.CenterSlot, now, system);
        _centerPart.IsVisible = _center.Text.Length > 0;
        if (_shown != cover) _cover.Background = (_shown = cover) is null ? null : new ImageBrush(cover) { Stretch = Stretch.UniformToFill };
        _cover.IsVisible = playing && cover is not null;
        _note.IsVisible = playing && cover is null;

        bool battery = _settings.RightSlot == IdleSlot.Battery && power.Percent is not null;
        _bolt.IsVisible = battery && power.PluggedIn;
        _right.Foreground = battery && power is { Percent: <= 20, PluggedIn: false } ? Palette.Red : _palette.Text;
    }

    // Kedua sisi mendapat ruang yang sama, supaya bagian tengahnya tepat di tengah notch.
    protected override Size MeasureOverride(Size available)
    {
        foreach (var part in Children) part.Measure(Size.Infinity);
        double side = Math.Max(_leftPart.DesiredSize.Width, _rightPart.DesiredSize.Width) + Side, middle = _centerPart.DesiredSize.Width;
        return new(Math.Ceiling(Math.Max(Least, 2 * side + (middle > 0 ? middle + 28 : 24))), Children.Max(c => c.DesiredSize.Height));
    }

    protected override Size ArrangeOverride(Size size)
    {
        Place(_leftPart, Side);
        Place(_centerPart, (size.Width - _centerPart.DesiredSize.Width) / 2);
        Place(_rightPart, size.Width - Side - _rightPart.DesiredSize.Width);
        return size;

        void Place(Control part, double x) => part.Arrange(new Rect(x, 0, part.DesiredSize.Width, size.Height));
    }
}
