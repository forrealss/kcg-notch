using System.Windows.Threading;
using Lekuk.App.Docking;
using Lekuk.Core.Control;
using Lekuk.Core.Daily;

namespace Lekuk.App.Spotlight;

/// <summary>Membuka Spotlight dari tombol Windows, pintasan, tombol Menu Mulai dan ikon cari di Dock dan bar, atau menu di dekat jam.</summary>
public sealed class SpotlightHost : IDisposable
{
    private readonly AppServices _app;
    private readonly DockHost _dock;
    private readonly DispatcherTimer _warm = new() { Interval = TimeSpan.FromSeconds(4) };
    private SpotlightWindow? _window;
    private bool _busy;

    public SpotlightHost(AppServices app, DockHost dock)
    {
        (_app, _dock) = (app, dock);
        app.ToggleSpotlight = Toggle;
        app.Input.Pressed += OnHotkey;
        app.Input.WindowsKey += Toggle;
        // Disiapkan saat KCG Notch sudah tenang, supaya tekanan tombol yang pertama pun langsung memunculkannya.
        _warm.Tick += (_, _) => { _warm.Stop(); if (_app.Settings.Current.StartWindowsKey) Window.Warm(); };
        _warm.Start();
    }

    private SpotlightWindow Window => _window ??= new(_app, _dock);

    private void OnHotkey(HotkeyAction action) { if (action is HotkeyAction.Search or HotkeyAction.Launcher) Toggle(); }

    public async void Toggle()
    {
        if (_window is { IsOpen: true }) { _window.Dismiss(true); return; }
        if (_busy) return;
        _busy = true;
        try { await Window.OpenAsync(); }
        finally { _busy = false; }
        if (_app.Settings.Current.StartSeeded) return;
        await StartPins.SeedAsync(_app);
        _window?.PinsChanged();
    }

    public void Dispose()
    {
        _warm.Stop();
        _app.Input.Pressed -= OnHotkey;
        _app.Input.WindowsKey -= Toggle;
        _window?.Close();
    }
}
