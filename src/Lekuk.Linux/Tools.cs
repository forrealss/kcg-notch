using System.Diagnostics;

namespace Lekuk.Platform;

/// <summary>Menjalankan program bantu desktop. Argumennya dikirim satu per satu, tanpa shell, jadi isinya tidak pernah ditafsirkan sebagai perintah.</summary>
internal static class Tools
{
    private static readonly Dictionary<string, string?> Found = [];

    /// <summary>Letak program ini; null bila tidak terpasang.</summary>
    internal static string? Find(string name)
    {
        lock (Found)
        {
            if (Found.TryGetValue(name, out string? path)) return path;
            path = OperatingSystem.IsLinux() ? (Environment.GetEnvironmentVariable("PATH") ?? "/usr/bin:/bin").Split(':').Where(d => d.Length > 0).Select(d => Path.Combine(d, name)).FirstOrDefault(File.Exists) : null;
            return Found[name] = path;
        }
    }

    internal static bool Has(string name) => Find(name) is not null;

    private static ProcessStartInfo? Prepare(string name, string[] arguments, bool english)
    {
        if (Find(name) is not { } path) return null;
        var start = new ProcessStartInfo(path) { RedirectStandardOutput = true, RedirectStandardError = true, RedirectStandardInput = true };
        foreach (string a in arguments) start.ArgumentList.Add(a);
        if (english) start.Environment["LC_ALL"] = "C.UTF-8"; // keluarannya dibaca program, bukan orang
        return start;
    }

    /// <returns>Null bila programnya tidak ada, gagal, atau terlalu lama.</returns>
    internal static string? Read(string name, params string[] arguments) => ReadBytes(name, null, 5000, arguments) is { } bytes ? System.Text.Encoding.UTF8.GetString(bytes) : null;

    internal static byte[]? ReadBytes(string name, byte[]? input, int milliseconds, params string[] arguments)
    {
        if (Prepare(name, arguments, true) is not { } start) return null;
        try
        {
            using var process = Process.Start(start)!;
            process.ErrorDataReceived += (_, _) => { };
            process.BeginErrorReadLine();
            using var output = new MemoryStream();
            var reading = Task.Run(() => process.StandardOutput.BaseStream.CopyTo(output));
            if (input is not null) process.StandardInput.BaseStream.Write(input);
            process.StandardInput.Close();
            if (!process.WaitForExit(milliseconds)) { process.Kill(true); return null; }
            reading.Wait(1000);
            return process.ExitCode == 0 ? output.ToArray() : null;
        }
        catch (Exception ex) when (IsFailure(ex)) { return null; }
    }

    internal static bool Run(string name, params string[] arguments) => ReadBytes(name, null, 15_000, arguments) is not null;

    /// <summary>Membuka program lain dan membiarkannya berjalan sendiri, juga setelah KCG Notch ditutup.</summary>
    internal static bool Launch(string file, IEnumerable<string> arguments, string? folder = null)
    {
        try
        {
            // setsid melepasnya dari KCG Notch, dan keluarannya tidak menumpuk di catatan sesi.
            var start = new ProcessStartInfo(Find("setsid") ?? file) { WorkingDirectory = folder ?? Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), RedirectStandardOutput = true, RedirectStandardError = true };
            if (Find("setsid") is not null) { start.ArgumentList.Add("--fork"); start.ArgumentList.Add(file); }
            foreach (string a in arguments) start.ArgumentList.Add(a);
            Process.Start(start)?.Dispose();
            return true;
        }
        catch (Exception ex) when (IsFailure(ex)) { return false; }
    }

    /// <summary>Membaca keluaran program yang terus berjalan, baris demi baris.</summary>
    internal static Process? Follow(string name, Action<string> line, params string[] arguments)
    {
        if (Prepare(name, arguments, true) is not { } start) return null;
        try
        {
            var process = Process.Start(start)!;
            process.OutputDataReceived += (_, e) => { if (e.Data is { } text) line(text); };
            process.ErrorDataReceived += (_, _) => { };
            process.BeginOutputReadLine();
            process.BeginErrorReadLine();
            return process;
        }
        catch (Exception ex) when (IsFailure(ex)) { return null; }
    }

    internal static void Stop(Process? process)
    {
        if (process is null) return;
        try { if (!process.HasExited) process.Kill(true); }
        catch (Exception ex) when (IsFailure(ex)) { }
        process.Dispose();
    }

    internal static bool IsFailure(Exception ex) => ex is System.ComponentModel.Win32Exception or InvalidOperationException or IOException or UnauthorizedAccessException or AggregateException or NotSupportedException;
}
