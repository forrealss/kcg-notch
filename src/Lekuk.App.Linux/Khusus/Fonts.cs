namespace Lekuk.App.Ui;

/// <summary>Huruf yang dibawa versi Linux. Nama huruf Windows di kode bersama diarahkan ke sini; cara membuatnya ada di Huruf/buat.py.</summary>
public static class Fonts
{
    private const string Home = "avares://hanzdeck/Huruf#";

    public static FontManagerOptions Options()
    {
        FontFamily text = new(Home + "HanzDeck Sans"), icons = new(Home + "HanzDeck Ikon"), hand = new(Home + "HanzDeck Tulis"), mono = new("DejaVu Sans Mono, Liberation Mono, Noto Sans Mono, Ubuntu Mono, monospace");
        return new()
        {
            DefaultFamilyName = Home + "HanzDeck Sans",
            // "Segoe UI" sengaja tidak dialihkan: bila pengguna memasangnya, huruf itu dipakai untuk aksara yang tidak ada di sini, misalnya Arab.
            FontFamilyMappings = new Dictionary<string, FontFamily>(StringComparer.OrdinalIgnoreCase)
            {
                ["Segoe UI Variable Display"] = text, ["Segoe UI Variable Text"] = text, ["Segoe Script"] = hand,
                ["Segoe Fluent Icons"] = icons, ["Segoe MDL2 Assets"] = icons, ["Cascadia Mono"] = mono, ["Consolas"] = mono,
            },
        };
    }
}
