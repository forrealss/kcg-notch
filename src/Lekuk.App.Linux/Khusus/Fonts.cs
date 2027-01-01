namespace Lekuk.App.Ui;

/// <summary>Huruf yang dibawa versi Linux. Nama huruf Windows di kode bersama diarahkan ke sini; cara membuatnya ada di Huruf/buat.py.</summary>
public static class Fonts
{
    private const string Home = "avares://kcgnotch/Huruf#";

    public static FontManagerOptions Options()
    {
        FontFamily text = new(Home + "KCG Notch Sans"), icons = new(Home + "KCG Notch Ikon"), hand = new(Home + "KCG Notch Tulis"), mono = new("DejaVu Sans Mono, Liberation Mono, Noto Sans Mono, Ubuntu Mono, monospace");
        return new()
        {
            DefaultFamilyName = Home + "KCG Notch Sans",
            // "Segoe UI" sengaja tidak dialihkan: bila pengguna memasangnya, huruf itu dipakai untuk aksara yang tidak ada di sini, misalnya Arab.
            FontFamilyMappings = new Dictionary<string, FontFamily>(StringComparer.OrdinalIgnoreCase)
            {
                ["Segoe UI Variable Display"] = text, ["Segoe UI Variable Text"] = text, ["Segoe Script"] = hand,
                ["Segoe Fluent Icons"] = icons, ["Segoe MDL2 Assets"] = icons, ["Cascadia Mono"] = mono, ["Consolas"] = mono,
            },
        };
    }
}
