using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Lekuk.App.Ui;
using Lekuk.Core;
using Lekuk.Core.Desk;
using Lekuk.Core.Search;

namespace Lekuk.App.Spotlight;

/// <summary>Rincian hasil yang terpilih: gambar besar, keterangan, dan yang bisa dilakukan dengannya.</summary>
public sealed class SpotlightDetails : DockPanel
{
    private readonly AppServices _app;
    private readonly StackPanel _top = new(), _facts = new() { Margin = new Thickness(0, 14, 0, 0) }, _actions = new() { VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(0, 10, 0, 0) };
    private SearchResult? _shown;

    public SpotlightDetails(AppServices app)
    {
        _app = app;
        Margin = new Thickness(18, 20, 14, 12);
        SetDock(_actions, Dock.Bottom);
        Children.Add(_actions);
        Children.Add(new StackPanel { Children = { _top, _facts } });
    }

    public double ActualScale { private get; set; } = 1;

    public void Show(SearchResult result, Action<SearchResult> run, Action? pin)
    {
        if (ReferenceEquals(_shown, result)) return;
        _shown = result;
        _top.Children.Clear();
        _facts.Children.Clear();
        _actions.Children.Clear();

        var picture = new Image { Height = 92, MaxWidth = 250, Stretch = Stretch.Uniform, HorizontalAlignment = HorizontalAlignment.Center };
        RenderOptions.SetBitmapScalingMode(picture, BitmapScalingMode.HighQuality);
        if (result.IconPath is { } path) { _top.Children.Add(picture); Load(picture, result, path); }
        else
        {
            var glyph = Make.Glyph(result.Glyph, 40);
            (glyph.HorizontalAlignment, glyph.Margin) = (HorizontalAlignment.Center, new Thickness(0, 24, 0, 20));
            _top.Children.Add(glyph);
        }
        bool answer = result.Kind == ResultKind.Answer;
        _top.Children.Add(Center(result.Title, "Strong", answer && result.Title.Length < 18 ? 26 : 16, 12));
        _top.Children.Add(Center(Subtitle(result), "Dim", 12.5, 4));

        if (result.App is { } app) Fact(T("Kategori"), SpotlightWindow.KindName(AppKinds.Of(app.Name, app.Path)));
        else if (result.Kind is ResultKind.File or ResultKind.Folder) ReadFacts(result);
        if (result.File.Length > 0) Fact(T("Lokasi"), Path.GetDirectoryName(result.File) is { Length: > 0 } folder ? folder : result.File);

        if (result.Waits) return;
        string main = result.Kind switch { ResultKind.Command => T("Jalankan"), ResultKind.Answer when result.Score > 1500 => T("Salin"), ResultKind.Web => result.StaysOpen ? T("Tanya AI") : T("Cari"), _ => T("Buka") };
        Act(result.Kind == ResultKind.Answer && result.Score > 1500 ? "\uE8C8" : "\uE8A7", main, "Enter", () => run(result));
        if (result.File.Length > 0) Act("\uE838", T("Buka lokasi berkas"), "Ctrl+Enter", () => Reveal(result, run));
        if (pin is not null) Act("\uE90E", T("Sematkan di Dock"), "", pin);
        if (result.Kind is ResultKind.File or ResultKind.Folder) Act("\uE8C8", T("Salin alamat"), "", () => { run(result with { Kind = ResultKind.Command, Run = () => _app.Shelf.Copy(result.File) }); });
    }

    public void Reveal(SearchResult result, Action<SearchResult> run)
    {
        if (result.File.Length > 0) run(result with { Run = () => Shell.Open("explorer.exe", $"/select,\"{result.File}\"") });
    }

    private string Subtitle(SearchResult result) => result.Kind switch
    {
        ResultKind.Folder => T("Folder"),
        ResultKind.File => Path.GetExtension(result.File) is { Length: > 1 } type ? T("Berkas {0}", type[1..].ToUpperInvariant()) : T("Berkas"),
        _ => result.Detail,
    };

    private static TextBlock Center(string text, string style, double size, double above)
    {
        var block = Make.Text(text, style, size);
        (block.TextAlignment, block.TextWrapping, block.TextTrimming, block.MaxHeight, block.Margin) = (TextAlignment.Center, TextWrapping.Wrap, TextTrimming.CharacterEllipsis, size * 2.8, new Thickness(0, above, 0, 0));
        return block.Own();
    }

    private async void Load(Image image, SearchResult result, string path)
    {
        // Yang sudah tampil kecil di daftar dipakai dulu, supaya gambarnya tidak berkedip kosong.
        image.Source = await IconLoader.GetAsync(path, 96) ?? image.Source;
        if (!ReferenceEquals(_shown, result)) return;
        image.Source = await IconLoader.GetAsync(path, (int)Math.Ceiling(160 * Math.Max(1, ActualScale))) ?? image.Source;
    }

    private async void ReadFacts(SearchResult result)
    {
        if (result.File.StartsWith(@"\\", StringComparison.Ordinal)) return; // folder jaringan bisa lama menjawab
        var facts = await Task.Run<(long? Size, DateTime Changed)?>(() =>
        {
            try { return result.Kind == ResultKind.Folder ? (null, Directory.GetLastWriteTime(result.File)) : new FileInfo(result.File) is { Exists: true } file ? (file.Length, file.LastWriteTime) : null; }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException) { return null; }
        });
        if (!ReferenceEquals(_shown, result) || facts is not { } read) return;
        if (read.Size is { } size) Fact(T("Ukuran"), Previews.Size(size));
        Fact(T("Diubah"), $"{L.Date(read.Changed, "d MMM yyyy")}, {L.Clock(read.Changed)}");
    }

    private void Fact(string name, string value)
    {
        var line = new DockPanel { Margin = new Thickness(6, 3, 6, 3) };
        var label = Make.Text(name, "Dim", 12.5);
        var text = Make.Text(value, null, 12.5).Own();
        (text.TextTrimming, text.TextAlignment, text.Margin, text.ToolTip) = (TextTrimming.CharacterEllipsis, TextAlignment.Right, new Thickness(14, 0, 0, 0), value.Length > 26 ? value : null);
        line.Children.Add(label);
        line.Children.Add(text);
        _facts.Children.Add(line);
    }

    private void Act(string icon, string label, string key, Action run)
    {
        var line = new DockPanel { Height = 32 };
        var glyph = Make.Glyph(icon, 14);
        glyph.Width = 26;
        line.Children.Add(glyph);
        if (key.Length > 0)
        {
            var hint = Make.Text(key, "Dim", 12);
            SetDock(hint, Dock.Right);
            line.Children.Add(hint);
        }
        line.Children.Add(new TextBlock { Text = label, FontSize = 13.5, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(4, 0, 4, 0), TextTrimming = TextTrimming.CharacterEllipsis });
        var button = Make.Clickable(line, run, "RowButton");
        button.Padding = new Thickness(6, 0, 8, 0);
        System.Windows.Automation.AutomationProperties.SetName(button, label);
        _actions.Children.Add(button);
    }
}
