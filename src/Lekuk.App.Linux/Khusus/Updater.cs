using System.Diagnostics;
using System.Formats.Tar;
using System.IO.Compression;
using Lekuk.Core;

namespace Lekuk.App;

/// <summary>Pembaruan versi Linux: paketnya dibuka di folder data, lalu dipasang dengan skrip pasang.sh di dalamnya.</summary>
internal static class Updater
{
    /// <summary>Angka keempatnya nomor beta; nol berarti dibangun sendiri.</summary>
    public static Version Version { get; } = typeof(Updater).Assembly.GetName().Version ?? new(0, 0, 0, 0);
    public static string Name(Version version) => version.Revision > 0 ? $"{version.ToString(3)} beta {version.Revision}" : version.ToString(3);

    private static string Home => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".local", "lib", "hanzdeck");
    public static bool IsInstalled => Path.TrimEndingDirectorySeparator(AppContext.BaseDirectory) == Home;

    public const string Source = Release.Recent;
    public static string Page => Release.All;
    public static Release? Parse(string json) => Release.ParseLinux(json);
    public static string FileName(Release release) => "hanzdeck.tar.gz";

    public static async Task RunAsync(string setup, string log, Action<string?>? restart)
    {
        string folder = Path.Combine(Path.GetDirectoryName(setup)!, "isi");
        await Task.Run(() =>
        {
            Directory.CreateDirectory(folder);
            using var file = File.OpenRead(setup);
            using var plain = new GZipStream(file, CompressionMode.Decompress);
            TarFile.ExtractToDirectory(plain, folder, false); // menolak isi yang keluar dari foldernya
        });
        string script = Directory.EnumerateDirectories(folder).Select(d => Path.Combine(d, "pasang.sh")).Single(File.Exists);
        using var run = Process.Start(new ProcessStartInfo("/bin/sh") { ArgumentList = { script }, Environment = { ["HANZDECK_PEMBARUAN"] = "1" }, UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true, WorkingDirectory = Path.GetDirectoryName(script)! })!;
        var (said, wrong) = (run.StandardOutput.ReadToEndAsync(), run.StandardError.ReadToEndAsync());
        await run.WaitForExitAsync();
        await File.WriteAllTextAsync(log, await said + await wrong);
        if (run.ExitCode != 0) throw new InvalidOperationException("Pemasang berhenti sebelum selesai.");
        restart?.Invoke(null);
    }
}
