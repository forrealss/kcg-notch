using System.Reflection;
using System.Text.Json;
using System.Text.RegularExpressions;
using Avalonia.Platform;
using Avalonia.Skia;
using Lekuk.App.Ui;
using Lekuk.Core;
using SkiaSharp;

namespace Lekuk.Linux.Tests;

/// <summary>Menjaga supaya perubahan di kode bersama tidak diam-diam merusak versi Linux.</summary>
public sealed partial class SharedTests
{
    private static readonly string Root = typeof(SharedTests).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>().Single(a => a.Key == "Akar").Value!;
    private static readonly string[] Files = [.. new[] { "Lekuk.App", "Lekuk.Core", "Lekuk.App.Linux" }.SelectMany(p => Directory.EnumerateFiles(Path.Combine(Root, "src", p), "*", SearchOption.AllDirectories))
        .Where(f => Path.GetExtension(f) is ".cs" or ".xaml" or ".axaml" && !Regex.IsMatch(f, @"[\\/](obj|bin)[\\/]"))];
    private static readonly string Code = string.Join('\n', Files.Select(File.ReadAllText));

    [GeneratedRegex(@"\\u(E[0-9A-Fa-f]{3}|F[0-8][0-9A-Fa-f]{2})|&#x([Ee][0-9A-Fa-f]{3}|[Ff][0-8][0-9A-Fa-f]{2});|([\ue000-\uf8ff])")]
    private static partial Regex Glyphs { get; }

    [Fact]
    public void Every_icon_in_the_code_exists_in_the_linux_icon_font()
    {
        using var font = SKTypeface.FromFile(Path.Combine(Root, "src/Lekuk.App.Linux/Huruf/KcgNotchIkon.ttf"));
        using var sized = new SKFont(font);
        var used = Glyphs.Matches(Code).Select(m => m.Groups[3].Success ? m.Groups[3].Value[0] : (int)Convert.ToUInt32(m.Groups[1].Success ? m.Groups[1].Value : m.Groups[2].Value, 16))
            .Concat(Enumerable.Range(0xE850, 11)).Concat(Enumerable.Range(0xE85A, 9)).Distinct().Order().ToArray();
        Assert.True(used.Length > 100);
        Assert.Equal("", string.Join(' ', used.Where(c => sized.GetGlyph(c) == 0).Select(c => c.ToString("X4")))); // tambahkan di Huruf/buat.py
    }

    [Fact]
    public void Linux_wording_still_belongs_to_a_text_in_use()
    {
        using var stream = typeof(Words).Assembly.GetManifestResourceStream("Kata.json")!;
        var own = JsonSerializer.Deserialize<Dictionary<string, Dictionary<string, string>>>(stream)!;
        string[] languages = [.. L.Available.Select(l => l.Code).Order()];
        foreach (var (key, texts) in own)
        {
            Assert.Contains(key.Replace("\"", "\\\""), Code);
            Assert.Equal(languages, texts.Keys.Order());
            Assert.All(texts.Values, t => Assert.DoesNotContain("Windows", t));
        }
        Assert.All(Words.Skipped, label => Assert.Contains(label, Code));
    }

    [Fact]
    public void Other_texts_only_swap_the_system_name()
    {
        L.Use(AppLanguage.English, System.Globalization.CultureInfo.GetCultureInfo("en-US"));
        try
        {
            Assert.Equal("Follow Linux", Words.Adapt("Ikuti Windows", "Follow Windows"));
            Assert.Equal("Windows that are open", Words.Adapt("Jendela yang terbuka", "Windows that are open"));
            Assert.Equal("Open file manager", Words.Adapt("Buka File Explorer", "Open File Explorer"));
        }
        finally { L.Use(AppLanguage.Indonesian, System.Globalization.CultureInfo.GetCultureInfo("id-ID")); }
    }

    [Fact]
    public void Text_fonts_measure_like_the_windows_ones()
    {
        // Lebar dan tinggi baris Segoe UI, supaya tata letak bersama tidak bergeser.
        using var font = SKTypeface.FromFile(Path.Combine(Root, "src/Lekuk.App.Linux/Huruf/KcgNotchSans-Regular.ttf"));
        using var sized = new SKFont(font, 2048) { Subpixel = true, Hinting = SKFontHinting.None };
        Assert.Equal(1104, sized.MeasureText("0"), 1f);
        Assert.Equal((2210, 514), ((int)-sized.Metrics.Ascent, (int)sized.Metrics.Descent));
    }
}
