using System.Globalization;
using Lekuk.Core;
using Lekuk.Core.Daily;
using Lekuk.Core.Search;

namespace Lekuk.Tests;

public class SpotlightTests
{
    private sealed record Hit(string Name, ResultKind Kind, int Score);
    private static readonly HashSet<ResultKind> None = [];
    private static List<ResultGroup<Hit>> Group(Hit[] all, HashSet<ResultKind>? open = null, Hit? keep = null) => ResultGroups.Build(all, h => h.Kind, h => h.Score, open ?? None, keep);

    [Fact]
    public void Best_result_comes_first_and_is_not_repeated()
    {
        Hit app = new("Notes", ResultKind.App, 1000), file = new("notes.txt", ResultKind.File, 900), web = new("web", ResultKind.Web, 0);
        var groups = Group([file, web, app]);
        Assert.Equal([null, ResultKind.File, ResultKind.Web], groups.Select(g => g.Kind));
        Assert.Same(app, groups[0].Items.Single());
    }

    [Fact]
    public void Web_is_never_the_best_result()
    {
        var groups = Group([new("web", ResultKind.Web, 0)]);
        Assert.Equal([ResultKind.Web], groups.Select(g => g.Kind));
    }

    [Fact]
    public void Late_files_do_not_replace_the_result_already_on_top()
    {
        Hit app = new("Laporan App", ResultKind.App, 600), file = new("laporan", ResultKind.File, 960);
        Assert.Same(app, Group([app, file], keep: app)[0].Items.Single());
        Assert.Same(file, Group([app, file])[0].Items.Single());
    }

    [Fact]
    public void Long_groups_are_shortened_until_opened()
    {
        Hit[] files = [.. Enumerable.Range(0, 30).Select(i => new Hit($"{i}", ResultKind.File, 500 - i))];
        var closed = Group(files).Single(g => g.Kind == ResultKind.File);
        Assert.Equal((5, 15), (closed.Items.Count, closed.Hidden));
        var opened = Group(files, [ResultKind.File]).Single(g => g.Kind == ResultKind.File);
        Assert.Equal((ResultGroups.Most, 0), (opened.Items.Count, opened.Hidden));
    }

    [Theory]
    [InlineData("Visual Studio Code", AppKind.Developer)]
    [InlineData("Adobe Photoshop 2026", AppKind.Creative)]
    [InlineData("YouTube Music", AppKind.Entertainment)]
    [InlineData("Google Chrome", AppKind.Internet)]
    [InlineData("WhatsApp", AppKind.Social)]
    [InlineData("Word", AppKind.Work)]
    [InlineData("7-Zip File Manager", AppKind.Utilities)]
    [InlineData("Notepad++", AppKind.Developer)]
    [InlineData("Notepad", AppKind.Utilities)]
    [InlineData("Aplikasi Entah Apa", AppKind.Other)]
    [InlineData("Online Storyteller", AppKind.Other)] // "line" dan "store" di tengah kata tidak dihitung
    public void Apps_are_sorted_by_name(string name, AppKind expected) => Assert.Equal(expected, AppKinds.Of(name));

    [Fact]
    public void Games_are_recognised_by_folder() => Assert.Equal(AppKind.Games, AppKinds.Of("Hollow Knight", @"D:\Steam\steamapps\common\Hollow Knight\hk.exe"));

    [Theory]
    [InlineData("github.com/hanz", "https://github.com/hanz")]
    [InlineData("https://contoh.museum", "https://contoh.museum/")]
    [InlineData("www.bps.go.id", "https://www.bps.go.id/")]
    [InlineData("laporan.pdf", null)]
    [InlineData("3.14", null)]
    [InlineData("halo dunia.com", null)]
    [InlineData("javascript:alert(1)", null)]
    public void Only_real_addresses_open_a_site(string text, string? expected) => Assert.Equal(expected, WebAddress.Read(text));

    [Theory]
    [InlineData("tugas belanja besok", CommandKind.Task, "belanja besok")]
    [InlineData("Ingatkan saya untuk minum obat jam 8", CommandKind.Reminder, "minum obat jam 8")]
    [InlineData("remind me to call mom", CommandKind.Reminder, "call mom")]
    [InlineData("timer: 10 menit", CommandKind.Timer, "10 menit")]
    [InlineData("catat ide baru", CommandKind.Note, "ide baru")]
    public void Commands_are_read_from_the_first_words(string text, CommandKind kind, string rest) => Assert.Equal((kind, rest), QuickCommand.Read(text) is { } read ? (read.Kind, read.Text) : default);

    [Theory]
    [InlineData("tugas belanja besok jam 10", "Belanja")]
    [InlineData("task groceries tomorrow at 10", "Groceries")]
    public void The_sentence_is_read_in_the_language_of_its_command(string text, string title)
    {
        var now = new DateTime(2026, 12, 30, 9, 0, 0);
        var ask = QuickCommand.Read(text)!;
        var task = QuickText.In(ask.Language).Task(ask.Text, now);
        Assert.Equal((title, new DateTime(2026, 12, 31, 10, 0, 0)), (task.Title, task.When));
    }

    [Fact]
    public void Timer_length_may_be_written_in_any_language()
    {
        Assert.Equal(TimeSpan.FromMinutes(10), QuickText.Length("10 menit"));
        Assert.Equal(TimeSpan.FromMinutes(10), QuickText.Length("10 minutes"));
        Assert.Null(QuickText.Length("mie instan"));
    }

    [Theory]
    [InlineData("tugas")]
    [InlineData("tugasku banyak")]
    [InlineData("notepad")]
    [InlineData("timer ")]
    public void Unfinished_or_unrelated_text_is_not_a_command(string text) => Assert.Null(QuickCommand.Read(text));

    [Theory]
    [InlineData("10 menit", 10)]
    [InlineData("1 jam 30 menit", 90)]
    [InlineData("25", 25)]
    [InlineData("2 hari", null)]
    [InlineData("mie instan", null)]
    [InlineData("0", null)]
    public void Length_is_read_for_timers(string text, int? minutes)
    {
        var grammar = new QuickGrammar(QuickWords.For("id"), "id", CultureInfo.GetCultureInfo("id-ID"));
        Assert.Equal(minutes, grammar.Length(text)?.TotalMinutes is { } m ? (int)m : null);
    }

    [Fact]
    public void Length_understands_english()
    {
        var grammar = new QuickGrammar(QuickWords.For("en"), "en", CultureInfo.GetCultureInfo("en-US"));
        Assert.Equal(90, grammar.Length("1 hour 30 minutes")?.TotalMinutes);
    }
}
