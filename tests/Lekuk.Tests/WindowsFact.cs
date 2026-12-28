namespace Lekuk.Tests;

/// <summary>Tes untuk perilaku yang memang hanya ada di Windows, misalnya path dengan huruf drive atau penguncian berkas.</summary>
public sealed class WindowsFactAttribute : FactAttribute
{
    public WindowsFactAttribute() { if (!OperatingSystem.IsWindows()) Skip = "Khusus Windows."; }
}
