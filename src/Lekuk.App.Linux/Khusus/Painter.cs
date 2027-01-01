namespace Lekuk.App.Ui;

/// <summary>Pekerjaan gambar. Elemen Avalonia hanya boleh disentuh thread tampilan, jadi dikerjakan di sana saat sedang luang.</summary>
public static class Painter
{
    public static Task<T> Run<T>(Func<T> work) => Dispatcher.UIThread.InvokeAsync(work, DispatcherPriority.Background).GetTask();
}
