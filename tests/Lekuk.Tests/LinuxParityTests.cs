using System.Text.RegularExpressions;
using Lekuk.Core;
using Lekuk.Core.Control;
using Lekuk.Core.Widgets;

namespace Lekuk.Tests;

/// <summary>Fitur baru tidak boleh lupa dicatat di LINUX.md.</summary>
public sealed class LinuxParityTests
{
    private static readonly string[] Statuses = ["Sama", "Sebagian", "Belum", "Tidak berlaku"];

    private static string Document()
    {
        for (var folder = new DirectoryInfo(AppContext.BaseDirectory); folder is not null; folder = folder.Parent)
            if (Path.Combine(folder.FullName, "LINUX.md") is var file && File.Exists(file)) return File.ReadAllText(file);
        throw new FileNotFoundException("LINUX.md tidak ditemukan.");
    }

    [Fact]
    public void Every_page_widget_and_shortcut_has_a_linux_status()
    {
        var rows = Regex.Matches(Document(), @"^\| `(?<name>\w+\.\w+)` \| (?<status>[^|]*?) \| ?(?<note>[^|]*?) ?\|\r?$", RegexOptions.Multiline);
        string[] wanted = [.. Names<NotchPage>(), .. Names<WidgetKind>(), .. Names<HotkeyAction>()];
        // Yang hilang berarti fitur baru belum dicatat; yang berlebih berarti fiturnya sudah dihapus atau berganti nama.
        Assert.Equal(wanted.Order(StringComparer.Ordinal), rows.Select(r => r.Groups["name"].Value).Order(StringComparer.Ordinal));
        Assert.All(rows, r => Assert.Contains(r.Groups["status"].Value, Statuses));
        Assert.All(rows.Where(r => r.Groups["status"].Value is "Sebagian" or "Tidak berlaku"), r => Assert.NotEqual("", r.Groups["note"].Value));

        static IEnumerable<string> Names<T>() where T : struct, Enum => Enum.GetNames<T>().Select(n => $"{typeof(T).Name}.{n}");
    }

    [Fact]
    public void The_last_checked_version_is_written_once() =>
        Assert.Single(Regex.Matches(Document(), @"^Terakhir diperiksa untuk versi \d+\.\d+\.\d+\r?$", RegexOptions.Multiline));
}
