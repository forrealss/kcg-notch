using System.Globalization;
using Lekuk.Core.Control;
using Lekuk.Platform;

namespace Lekuk.Linux.Tests;

/// <summary>Membaca jawaban program dan berkas Linux.</summary>
public sealed class ReadingTests
{
    private static DesktopFile? App(string text, string culture = "id-ID") => DesktopFiles.Parse("uji.desktop", "/usr/share/applications/uji.desktop", text.Split('\n'), CultureInfo.GetCultureInfo(culture));

    [Fact]
    public void Desktop_file_uses_the_name_in_the_users_language()
    {
        const string text = "# komentar\n[Desktop Entry]\nType=Application\nName=Files\nName[id]=Berkas\nExec=nautilus --new-window %U\nIcon=org.gnome.Nautilus\nStartupWMClass=org.gnome.Nautilus\n[Desktop Action baru]\nName=Lain";
        Assert.Equal(("Berkas", "org.gnome.Nautilus", false), (App(text)!.Name, App(text)!.Icon, App(text)!.Hidden));
        Assert.Equal("Files", App(text, "en-US")!.Name);
        Assert.True(App(text + "\n", "en-US") is not null && App(text.Replace("Icon=", "NoDisplay=true\nIcon="))!.Hidden);
        Assert.Null(App("[Desktop Entry]\nType=Link\nName=X"));
        Assert.Null(App("Name=Tanpa kepala"));
    }

    [Fact]
    public void Command_keeps_quotes_and_never_goes_through_a_shell()
    {
        var app = App("[Desktop Entry]\nName=Uji\nIcon=ikon\nExec=\"/opt/aplikasi saya/uji\" --judul \"a \\\\$HOME; rm\" %i %c %F %k 50%%")!;
        Assert.Equal(["/opt/aplikasi saya/uji", "--judul", "a $HOME; rm", "--icon", "ikon", "Uji", "/x/a b.txt", "/x/c", "/usr/share/applications/uji.desktop", "50%"], DesktopFiles.Command(app, ["/x/a b.txt", "/x/c"]));
        Assert.Equal("Uji", DesktopFiles.Command(app, [])[5]);
    }

    [Fact]
    public void Wifi_names_may_contain_colons()
    {
        Assert.Equal(["*", "80", "WPA2", @"Kafe: lantai\2"], WifiNetworks.Fields(@"*:80:WPA2:Kafe\: lantai\\2"));
        var list = WifiNetworks.ReadList("*:60:WPA2:Rumah\n:90:WPA2:Rumah\n:70:WPA3:Baru\n:50::Umum\n:40:WPA1 WPA2 802.1X:Kantor\n:30:WPA2:\nrusak", new HashSet<string> { "Rumah" });
        Assert.Equal(["Rumah", "Baru", "Umum", "Kantor"], list.Select(n => n.Name));
        Assert.True(list[0] is { IsConnected: true, IsKnown: true, Lock: WifiLock.Wpa2 });
        Assert.Equal([WifiLock.Wpa3, WifiLock.Open, WifiLock.Other], list.Skip(1).Select(n => n.Lock));
    }

    [Fact]
    public void Sound_outputs_know_which_one_is_a_headset()
    {
        var found = AudioLinks.ReadSinks("Sink #1\n\tState: IDLE\n\tName: alsa_output.pci\n\tDescription: Speaker Laptop\n\tActive Port: analog-output-speaker\nSink #7\n\tName: bluez_output.AA\n\tDescription: WH-1000XM4\n\tProperties:\n\t\tdevice.form_factor = \"headset\"\n");
        Assert.Equal([("alsa_output.pci", "Speaker Laptop", false), ("bluez_output.AA", "WH-1000XM4", true)], found.Select(d => (d.Id, d.Name, d.IsHeadset)));
        Assert.Empty(AudioLinks.ReadSinks(""));
    }

    [Fact]
    public void Process_names_may_contain_brackets()
    {
        string stat = "42 (Web (isi) x) S " + string.Join(' ', Enumerable.Range(4, 40));
        Assert.Equal(("Web (isi) x", 14 + 15, 22, 24), ((string, long, long, long))ProcessLoad.ParseStat(stat)!.Value);
        Assert.Null(ProcessLoad.ParseStat("rusak"));
        Assert.Null(ProcessLoad.ParseStat("1 (x) S 1 2"));
    }

    [Fact]
    public void Graphics_card_without_a_reading_stays_empty()
    {
        var found = HardwareSensors.Nvidia("GeForce RTX 4050, 12, 48, 6144\nNVIDIA T400, [N/A], [N/A], 2048\nrusak").ToArray();
        Assert.Equal(2, found.Length);
        Assert.Equal(("NVIDIA GeForce RTX 4050", 12, 48), (found[0].Name, found[0].Load, found[0].Temperature));
        Assert.Equal("NVIDIA T400", found[1].Name);
        Assert.Null(found[1].Load);
        Assert.Empty(HardwareSensors.Nvidia(null));
    }

    [Fact]
    public void Notification_text_loses_its_markup_only() => Assert.Equal("Rani: 1 < 2 & besok", Notifications.Plain("<b>Rani</b>: 1 &lt; 2 &amp; <a href=\"x\">besok</a>"));

    [Fact]
    public void Shortcut_keys_survive_the_round_trip()
    {
        foreach (int key in new[] { 0x20, 0x41, 0x5A, 0x30, 0x39, 0x70, 0x7B, 0x60, 0x25, 0x2E, 0x1B, 0xAF, 0xBF })
            Assert.Equal(key, KeyCodes.FromSymbol(KeyCodes.Symbol(key)!.Value));
        Assert.Null(KeyCodes.Symbol(0xFF));
        Assert.Equal(8u | 4 | 1 | 64, KeyCodes.Modifiers(1 | 2 | 4 | 8));
    }
}
