namespace Lekuk.App.Linux;

/// <summary>Folder data menurut standar XDG, biasanya ~/.local/share/hanzdeck. LEKUK_DATA memindahkannya, misalnya untuk pengujian.</summary>
public static class DataFolder
{
    public static string Location => Environment.GetEnvironmentVariable("LEKUK_DATA") is { Length: > 0 } folder ? Path.GetFullPath(folder)
        : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData, Environment.SpecialFolderOption.DoNotVerify), "hanzdeck");

    /// <summary>Folder yang baru dibuat hanya bisa dibaca pemiliknya.</summary>
    public static string Open()
    {
        string folder = Location;
        if (OperatingSystem.IsWindows()) Directory.CreateDirectory(folder);
        else Directory.CreateDirectory(folder, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        return folder;
    }

    /// <summary>Kunci ini dilepas sistem sendiri saat prosesnya berakhir, termasuk bila macet.</summary>
    /// <returns>Null bila HanzDeck sudah berjalan dengan folder yang sama.</returns>
    public static IDisposable? TryLock(string folder)
    {
        try { return new FileStream(Path.Combine(folder, "hanzdeck.lock"), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None); }
        catch (IOException) { return null; }
    }
}
