using System.Security.Cryptography;
using System.Text.Json;

namespace Lekuk.Core;

/// <summary>Versi HanzDeck yang sudah dirilis di GitHub.</summary>
/// <param name="Setup">Alamat unduhan pemasangnya.</param>
/// <param name="Sha256">Sidik berkasnya menurut GitHub, huruf besar tanpa pemisah.</param>
public sealed record Release(Version Version, string Setup, long Size, string Sha256)
{
    private const string Repository = "hanzhighmekaniq/Lekuk";
    public const string Latest = $"https://api.github.com/repos/{Repository}/releases/latest";
    /// <summary>Halaman unduhan untuk dibuka di peramban.</summary>
    public const string Page = $"https://github.com/{Repository}/releases/latest";

    /// <summary>Rilis Linux ditandai prarilis dan bertag linux-v1.5.2-beta.2, jadi dicari di daftar, bukan di rilis terbaru.</summary>
    public const string Recent = $"https://api.github.com/repos/{Repository}/releases?per_page=30";
    public const string All = $"https://github.com/{Repository}/releases";

    /// <returns>Null bila bukan rilis yang bisa dipasang: masih draf, tanpa pemasang, atau tanpa sidik yang bisa dicocokkan.</returns>
    /// <exception cref="JsonException">Bukan jawaban dari GitHub.</exception>
    public static Release? Parse(string json)
    {
        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;
        if (root.ValueKind != JsonValueKind.Object || Flag(root, "draft") || Flag(root, "prerelease")) return null;
        if (!Version.TryParse(Text(root, "tag_name").TrimStart('v'), out var version) || version.Build < 0) return null;
        return Find(root, version, $"HanzDeck-{version}-setup.exe");
    }

    /// <summary>Rilis Linux terbaru dari daftar rilis. Angka keempat versinya nomor beta.</summary>
    /// <exception cref="JsonException">Bukan jawaban dari GitHub.</exception>
    public static Release? ParseLinux(string json)
    {
        using var document = JsonDocument.Parse(json);
        if (document.RootElement.ValueKind != JsonValueKind.Array) return null;
        const string start = "linux-v", beta = "-beta.";
        return document.RootElement.EnumerateArray().Where(r => r.ValueKind == JsonValueKind.Object && !Flag(r, "draft")).Select(r =>
        {
            string tag = Text(r, "tag_name");
            int at = tag.IndexOf(beta, StringComparison.Ordinal);
            if (!tag.StartsWith(start, StringComparison.Ordinal) || at < 0) return null;
            string plain = tag[start.Length..at];
            return Version.TryParse($"{plain}.{tag[(at + beta.Length)..]}", out var version) && version.Revision > 0 ? Find(r, version, $"HanzDeck-{plain}-linux-x64.tar.gz") : null;
        }).OfType<Release>().MaxBy(r => r.Version);
    }

    private static Release? Find(JsonElement root, Version version, string name)
    {
        if (!root.TryGetProperty("assets", out var assets) || assets.ValueKind != JsonValueKind.Array) return null;
        foreach (var asset in assets.EnumerateArray())
        {
            if (Text(asset, "name") != name) continue;
            string url = Text(asset, "browser_download_url"), digest = Text(asset, "digest");
            if (!url.StartsWith("https://github.com/", StringComparison.Ordinal) || !digest.StartsWith("sha256:", StringComparison.Ordinal) || digest.Length != 7 + 64) return null;
            return asset.TryGetProperty("size", out var size) && size.TryGetInt64(out long bytes) && bytes > 0 ? new(version, url, bytes, digest[7..].ToUpperInvariant()) : null;
        }
        return null;
    }

    /// <summary>Hanya berkas yang persis sama dengan yang dirilis yang boleh dijalankan.</summary>
    public bool Matches(Stream file)
    {
        file.Position = 0;
        return file.Length == Size && Convert.ToHexString(SHA256.HashData(file)) == Sha256;
    }

    private static string Text(JsonElement at, string name) => at.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString()! : "";
    private static bool Flag(JsonElement at, string name) => at.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.True;
}
