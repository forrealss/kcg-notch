using Lekuk.Core.Docking;
using Lekuk.Platform;

namespace Lekuk.App.Docking;

/// <summary>Aplikasi yang disematkan di baris atas Spotlight. Isi awalnya sama dengan sematan di Menu Mulai Windows.</summary>
internal static class StartPins
{
    /// <summary>Hanya bekerja sekali; membaca sematan Windows bisa beberapa detik.</summary>
    public static async Task SeedAsync(AppServices app)
    {
        if (app.Settings.Current.StartSeeded) return;
        try
        {
            var apps = await app.Apps.GetAsync();
            var match = new AppMatch(apps.Select(a => new KnownApp(a.Name, a.Target, a.Path)));
            var pins = StartLayout.Read(await WindowsUser.StartLayoutAsync(app.Folder));
            var items = await StaTask.Run(() => pins.Select(p => Resolve(p, match, apps)).OfType<DockItem>().DistinctBy(i => i.Target.ToLowerInvariant()).ToArray());
            app.Settings.Update(s => { s.StartSeeded = true; if (s.StartPins.Length == 0) s.StartPins = items; });
        }
        catch (Exception ex) when (ex is System.Runtime.InteropServices.COMException or System.IO.IOException or UnauthorizedAccessException) { app.Settings.Update(s => s.StartSeeded = true); }
    }

    private static DockItem? Resolve(StartPin pin, AppMatch match, IReadOnlyList<InstalledApp> apps)
    {
        if (pin.Id.Length > 0) return apps.FirstOrDefault(a => a.Target.Equals(AppMatch.Folder + pin.Id, StringComparison.OrdinalIgnoreCase)) is { } app ? new(DockKind.App, app.Name, app.Target) : null;
        string file = Environment.ExpandEnvironmentVariables(pin.Link);
        if (!System.IO.File.Exists(file)) return null;
        var link = ShortcutFiles.Read(file);
        return match.Pin(link.Name, link.Path, link.Id, link.Target, link.Arguments);
    }
}
