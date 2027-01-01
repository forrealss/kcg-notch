using System.Collections.Frozen;
using System.Text.Json;
using Lekuk.Core;

namespace Lekuk.App.Ui;

/// <summary>Menyesuaikan tulisan bersama untuk Linux. Yang isinya memang berbeda ada di Kata.json; sisanya cukup mengganti nama sistemnya.</summary>
internal static class Words
{
    private static readonly FrozenDictionary<string, Dictionary<string, string>> Own = Load();

    /// <summary>Pengaturan yang tidak ada artinya di Linux. Alasannya dicatat di LINUX.md.</summary>
    internal static readonly FrozenSet<string> Skipped = FrozenSet.Create(
        "Sembunyikan taskbar Windows", "Taskbar kembali sendiri saat Dock dimatikan atau KCG Notch ditutup, juga bila KCG Notch berhenti mendadak.",
        "Ikon tersembunyi", "Sertakan ikon tersembunyi (uji coba)", "Ikon tersembunyi membuka panel milik Windows, yang tidak selalu mau tampil saat taskbar disembunyikan.",
        "Ikon tersembunyi masih uji coba: membuka panel milik Windows, yang tidak selalu mau tampil saat taskbar disembunyikan.",
        "Tombol Windows membuka Spotlight", "Pintasan lain seperti Win+E dan Win+D tetap bekerja. Di aplikasi layar penuh, tombol Windows dibiarkan membuka menu bawaan.",
        "Samakan dengan Menu Mulai Windows",
        "Pratinjau berkas", "Tekan Spasi di File Explorer atau desktop", "Tekan Spasi pada berkas yang dipilih untuk melihat isinya, dan tekan lagi untuk menutup. Panah berpindah ke berkas lain.",
        "Terpejam saat kata sandi diketik", "KCG Notch hanya menanyakan ke Windows apakah kolom yang dipakai kolom sandi. Isinya tidak pernah dibaca.",
        "Pasang di semua layar", "Cast");

    internal static void Start() => L.Adapt = Adapt;

    // Dilihat dari teks Indonesianya, karena di bahasa Inggris "windows" juga berarti jendela.
    internal static string Adapt(string key, string text) =>
        Own.TryGetValue(key, out var own) && own.TryGetValue(L.Current.Code, out string? found) ? found
        : key.Contains("Windows", StringComparison.Ordinal) ? text.Replace("Windows", "Linux", StringComparison.Ordinal) : text;

    private static FrozenDictionary<string, Dictionary<string, string>> Load()
    {
        using var stream = typeof(Words).Assembly.GetManifestResourceStream("Kata.json")!;
        return JsonSerializer.Deserialize<Dictionary<string, Dictionary<string, string>>>(stream)!.ToFrozenDictionary();
    }
}
