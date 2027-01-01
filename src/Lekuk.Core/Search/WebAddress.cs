using System.Text.RegularExpressions;

namespace Lekuk.Core.Search;

/// <summary>Mengenali alamat situs yang diketik langsung, misalnya "github.com/hanz".</summary>
public static partial class WebAddress
{
    // Akhiran umum saja, supaya nama berkas seperti "laporan.pdf" tetap dicari sebagai berkas.
    private static readonly HashSet<string> Endings = new("com net org id io dev app co me ai gov edu info xyz tv gg my sg uk ru es us de fr jp kr cn in au nz ca br eu online site store blog cloud tech link page to".Split(' '), StringComparer.OrdinalIgnoreCase);

    public static string? Read(string text)
    {
        text = text.Trim();
        if (Shape().Match(text) is not { Success: true } m) return null;
        bool explicitly = m.Groups["scheme"].Success || text.StartsWith("www.", StringComparison.OrdinalIgnoreCase);
        if (!explicitly && !Endings.Contains(m.Groups["end"].Value)) return null;
        return Uri.TryCreate(m.Groups["scheme"].Success ? text : "https://" + text, UriKind.Absolute, out var address) ? address.AbsoluteUri : null;
    }

    [GeneratedRegex(@"^(?<scheme>https?://)?(?:[a-z0-9](?:[a-z0-9-]*[a-z0-9])?\.)+(?<end>[a-z]{2,})(?::\d{1,5})?(?:[/?#]\S*)?$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Shape();
}
