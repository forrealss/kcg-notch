namespace Lekuk.App.Linux;

/// <summary>Galat yang tidak terduga dicatat di folder data, hanya di komputer ini.</summary>
public static class ErrorLog
{
    private const int Largest = 256 * 1024;
    private static readonly Lock Gate = new();

    public static void Watch(string folder)
    {
        string file = Path.Combine(folder, "galat.txt");
        AppDomain.CurrentDomain.UnhandledException += (_, e) => Write(file, e.ExceptionObject);
        TaskScheduler.UnobservedTaskException += (_, e) => { Write(file, e.Exception); e.SetObserved(); };
    }

    private static void Write(string file, object error)
    {
        lock (Gate)
        {
            try
            {
                if (File.Exists(file) && new FileInfo(file).Length > Largest) File.Delete(file);
                File.AppendAllText(file, $"{DateTime.Now:yyyy-MM-dd HH:mm:ss}  HanzDeck {typeof(ErrorLog).Assembly.GetName().Version?.ToString(3)}\n{error}\n\n");
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        }
    }
}
