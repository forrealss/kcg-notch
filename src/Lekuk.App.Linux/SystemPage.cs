using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;
using Lekuk.Core;

namespace Lekuk.App.Linux;

/// <summary>Beban prosesor, memori, suhu, dan baterai. Yang tidak dimiliki komputernya tidak ditampilkan.</summary>
public sealed class SystemPage : UniformGrid
{
    private readonly Palette _palette;
    private readonly Dial _cpu, _ram, _heat, _battery;

    public SystemPage(Palette palette)
    {
        _palette = palette;
        Rows = 1;
        (_cpu, _ram, _heat, _battery) = (new(palette, "CPU"), new(palette, "RAM"), new(palette, T("Suhu")), new(palette, T("Baterai")));
        Children.AddRange([_cpu, _ram, _heat, _battery]);
    }

    public void Update(int? cpu, MemoryState? memory, int? temperature, PowerState power)
    {
        _cpu.Set(cpu / 100.0, cpu is { } c ? $"{c}%" : "–", "", _palette.Accent);
        _ram.Set(memory?.Percent / 100.0, memory is { } m ? $"{m.Percent}%" : "–", memory is { } n ? string.Create(Culture, $"{n.UsedGB:0.0} / {n.TotalGB:0} GB") : "", _palette.Accent);
        _heat.IsVisible = temperature is not null;
        _heat.Set(temperature / 100.0, $"{temperature}°", "", HardwareState.IsHot(temperature) ? Palette.Red : _palette.Accent);
        _battery.IsVisible = power.Percent is not null;
        _battery.Set(power.Percent / 100.0, $"{power.Percent}%", power.Remaining is { } left ? left.ToString(@"h\:mm", Culture) : "",
            power is { Percent: <= 20, PluggedIn: false } ? Palette.Red : _palette.Accent);
    }

    private sealed class Dial : StackPanel
    {
        private readonly Ring _ring;
        private readonly TextBlock _value, _detail;

        public Dial(Palette palette, string name)
        {
            VerticalAlignment = VerticalAlignment.Center;
            Spacing = 2;
            _ring = new(palette.Track);
            (_value, _detail) = (Make.Text(18, palette.Text, FontWeight.SemiBold), Make.Text(12, palette.Dim));
            var title = Make.Text(13, palette.Text, FontWeight.SemiBold);
            title.Text = name;
            title.Margin = new Thickness(0, 8, 0, 0);
            foreach (var text in new[] { _value, title, _detail }) text.HorizontalAlignment = HorizontalAlignment.Center;
            Children.AddRange([new Panel { Width = 74, Height = 74, Children = { _ring, _value } }, title, _detail]);
        }

        public void Set(double? share, string value, string detail, IBrush color)
        {
            _ring.Set(share ?? 0, color);
            (_value.Text, _detail.Text) = (value, detail);
        }
    }
}
