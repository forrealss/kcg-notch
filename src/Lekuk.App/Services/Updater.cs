using System.Diagnostics;
using System.IO;
using Lekuk.Core;

namespace Lekuk.App;

/// <summary>Bagian pembaruan yang berbeda di tiap sistem. Versi Linux punya isinya sendiri dengan nama yang sama.</summary>
internal static class Updater
{
    public static Version Version { get; } = typeof(Updater).Assembly.GetName().Version is { } v ? new(v.Major, v.Minor, v.Build) : new(0, 0, 0);
    public static string Name(Version version) => version.ToString();

    /// <summary>Hanya KCG Notch yang dipasang lewat pemasangnya; yang dijalankan dari folder proyek diarahkan ke halaman unduhan.</summary>
    public static bool IsInstalled => File.Exists(Path.Combine(AppContext.BaseDirectory, "unins000.exe"));

    public const string Source = Release.Latest;
    public static string Page => Release.Page;
    public static Release? Parse(string json) => Release.Parse(json);
    public static string FileName(Release release) => $"KcgNotch-{release.Version}-setup.exe";

    /// <summary>Memasang berkas yang sidiknya sudah cocok. KCG Notch ditutup oleh pemasangnya; bila ini selesai, berarti gagal.</summary>
    /// <param name="log">Catatan pemasangan, untuk mencari sebab bila gagal.</param>
    public static async Task RunAsync(string setup, string log, Action<string?>? restart)
    {
        // Jendela kemajuannya tampil, tanpa tombol Batal.
        using var run = Process.Start(new ProcessStartInfo(setup) { ArgumentList = { "/SILENT", "/SUPPRESSMSGBOXES", "/NORESTART", "/NOCANCEL", "/LOG=" + log }, UseShellExecute = true, WorkingDirectory = Path.GetTempPath() });
        // Pemasangnya menutup KCG Notch. Bila ternyata berhenti lebih dulu, berarti gagal.
        if (run is not null) await run.WaitForExitAsync();
        throw new InvalidOperationException("Pemasang berhenti sebelum selesai.");
    }
}
