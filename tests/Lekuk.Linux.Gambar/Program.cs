using System.Globalization;
using Avalonia;
using Avalonia.Headless;
using Avalonia.Threading;
using Lekuk.App;
using Lekuk.Core;

CultureInfo.CurrentCulture = CultureInfo.DefaultThreadCurrentCulture = L.Gregorian(CultureInfo.CurrentCulture);
string folder = Path.GetFullPath(args[0]);
int code = 0;
Lekuk.App.Ui.Probe.Frame = window =>
{
    if (Environment.GetEnvironmentVariable("LEKUK_POHON") is { Length: > 0 } wanted) Tree(window, 0, wanted);
    return window.CaptureRenderedFrame();
};
AppBuilder.Configure<App>().UseSkia().UseHarfBuzz().With(Lekuk.App.Ui.Fonts.Options()).UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false }).AfterSetup(_ => Dispatcher.UIThread.Post(async () =>
{
    await Diagnostics.RunAsync(folder, "--snapshot");
    code = File.Exists(Path.Combine(folder, "galat.txt")) ? 1 : 0;
    Dispatcher.UIThread.BeginInvokeShutdown(DispatcherPriority.Normal);
})).SetupWithoutStarting();
Dispatcher.UIThread.MainLoop(CancellationToken.None);
if (code != 0) Console.Error.WriteLine(File.ReadAllText(Path.Combine(folder, "galat.txt")));
return code;

// LEKUK_POHON=clip menulis susunan elemen beserta ukurannya; berguna saat ada yang terpotong.
static void Tree(Avalonia.Visual at, int deep, string wanted)
{
    string more = at is Avalonia.Controls.ScrollViewer s ? $" isi {s.Extent} tampak {s.Viewport}" : "";
    Console.WriteLine($"{new string(' ', deep)}{at.GetType().Name}#{at.Name} {at.Bounds}{(at.ClipToBounds ? " CLIP" : "")}{(at.Effect is null ? "" : " EFEK")}{more}");
    foreach (var child in Avalonia.VisualTree.VisualExtensions.GetVisualChildren(at)) Tree(child, deep + 1, wanted);
}
