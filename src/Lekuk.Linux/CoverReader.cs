namespace Lekuk.Linux;

/// <summary>
/// Sampul lagu dari alamat yang diberikan pemutar. Alamatnya bisa berasal dari halaman web, jadi tidak dipercaya:
/// hanya berkas biasa, HTTPS, dan data gambar, semuanya dengan batas ukuran.
/// </summary>
public sealed class CoverReader : IDisposable
{
    public const int Largest = 20_000_000;

    private readonly HttpClient _http;
    private string? _address;
    private byte[]? _cover;

    public CoverReader(HttpMessageHandler? handler = null)
    {
        _http = new(handler ?? new SocketsHttpHandler { MaxAutomaticRedirections = 3, ConnectTimeout = TimeSpan.FromSeconds(5) })
        {
            Timeout = TimeSpan.FromSeconds(10),
            MaxResponseContentBufferSize = Largest,
        };
    }

    public async Task<byte[]?> ReadAsync(string? address)
    {
        if (address == _address) return _cover;
        byte[]? cover;
        try { cover = await FetchAsync(address); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or HttpRequestException or OperationCanceledException or FormatException)
        {
            return null; // tidak diingat, supaya dicoba lagi pada pembacaan berikutnya
        }
        (_address, _cover) = (address, cover);
        return cover;
    }

    private async Task<byte[]?> FetchAsync(string? address)
    {
        const string data = "data:image/", base64 = ";base64,";
        if (string.IsNullOrEmpty(address)) return null;
        if (address.StartsWith(data, StringComparison.OrdinalIgnoreCase))
        {
            int at = address.IndexOf(base64, StringComparison.OrdinalIgnoreCase);
            return at < 0 || address.Length > Largest / 3 * 4 ? null : Convert.FromBase64String(address[(at + base64.Length)..]);
        }
        if (!Uri.TryCreate(address, UriKind.Absolute, out var uri)) return null;
        if (uri.IsFile)
        {
            // Perangkat dan pipa, misalnya /dev/zero, panjangnya nol; membacanya tidak akan pernah selesai.
            var file = new FileInfo(uri.LocalPath);
            return uri.Host.Length == 0 && file is { Exists: true, Length: > 0 and <= Largest } ? await File.ReadAllBytesAsync(file.FullName) : null;
        }
        if (uri.Scheme != Uri.UriSchemeHttps) return null;
        using var answer = await _http.GetAsync(uri);
        return answer.IsSuccessStatusCode && answer.Content.Headers.ContentType?.MediaType?.StartsWith("image/", StringComparison.OrdinalIgnoreCase) == true
            ? await answer.Content.ReadAsByteArrayAsync() : null;
    }

    public void Dispose() => _http.Dispose();
}
