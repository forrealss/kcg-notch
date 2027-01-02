using Lekuk.Platform;

namespace Lekuk.Linux.Tests;

/// <summary>Selebihnya diuji di GNOME sungguhan oleh installer/linux/uji-gnome.sh.</summary>
public sealed class TopPanelTests
{
    [Theory]
    [InlineData("GNOME", true)]
    [InlineData("ubuntu:GNOME", true)]
    [InlineData("GNOME-Classic:GNOME", true)]
    [InlineData("Budgie:GNOME", false)]
    [InlineData("GNOME-Flashback:GNOME", false)]
    [InlineData("KDE", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void Only_gnome_shell_has_a_panel_to_replace(string? desktops, bool expected) => Assert.Equal(expected, TopPanel.HasShell(desktops));
}
