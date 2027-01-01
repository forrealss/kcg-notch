using Lekuk.Core;
using Lekuk.Core.Control;
using Lekuk.Core.Media;

namespace Lekuk.Tests;

public class LyricsSizingTests
{
    [Theory]
    [InlineData(1920, 1080, 2)]
    [InlineData(3440, 1440, 1440 / 540.0)] // layar lebar dibatasi tingginya
    [InlineData(1080, 1920, 1080 / 960.0)] // layar tegak dibatasi lebarnya
    [InlineData(800, 480, 1)]
    public void Huruf_membesar_menurut_layarnya(double width, double height, double expected) => Assert.Equal(expected, LyricsSizing.Growth(width, height), 6);

    [Fact]
    public void Baris_yang_terlalu_tinggi_dikecilkan_sampai_muat()
    {
        Assert.Equal(1, LyricsSizing.Shrink(500, 1080));
        Assert.Equal(756, 1000 * LyricsSizing.Shrink(1000, 1080), 6);
        Assert.Equal(1, LyricsSizing.Shrink(0, 1080));
    }

    [Fact]
    public void Pintasan_kunci_lirik_ditambahkan_ke_pengaturan_lama()
    {
        var old = Hotkey.Defaults.Where(h => h.Action != HotkeyAction.LyricsLock).ToArray();
        Assert.Equal("Ctrl+Alt+K", Hotkey.Normalize(old).Single(h => h.Action == HotkeyAction.LyricsLock).Combo?.ToString());
    }

    [Fact]
    public void Layar_penuh_mati_secara_bawaan() => Assert.False(new AppSettings().LyricsFull);
}
