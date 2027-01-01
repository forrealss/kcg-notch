using System.IO;
using Lekuk.App.Pages;
using Lekuk.Core;
using Lekuk.Core.Daily;
using Lekuk.Core.Docking;
using Lekuk.Core.Search;
using Lekuk.Platform;

namespace Lekuk.App;

/// <param name="IconPath">Ikon asli aplikasi atau berkas; bila null dipakai <paramref name="Glyph"/>.</param>
/// <param name="StaysOpen">Hasilnya dibuka di notch, jadi notch tidak ditutup dulu.</param>
public sealed record SearchResult(string Title, string Detail, string Glyph, Action Run, int Score, string? IconPath = null, bool StaysOpen = false)
{
    public ResultKind Kind { get; init; } = ResultKind.Web;
    /// <summary>Aplikasi yang diwakili hasil ini.</summary>
    public InstalledApp? App { get; init; }
    /// <summary>Alamat berkas, folder, atau program yang bisa ditunjukkan di File Explorer; kosong bila tidak ada.</summary>
    public string File { get; init; } = "";
    /// <summary>Hanya keterangan: belum ada yang bisa dijalankan.</summary>
    public bool Waits { get; init; }
}

/// <summary>Pencarian aplikasi, berkas, halaman, pengaturan, dan hitungan singkat.</summary>
public sealed class SearchService(AppServices app)
{
    private IReadOnlyList<InstalledApp> _apps = [];

    /// <summary>Menyiapkan daftar aplikasi sebelum pengguna selesai mengetik huruf pertama.</summary>
    public async Task PrepareAsync() => _apps = await app.Apps.GetAsync();

    /// <summary>Berkas contoh untuk pemeriksa tampilan.</summary>
    internal IReadOnlyList<string>? SampleFiles { get; set; }

    public IReadOnlyList<SearchResult> Quick(string query) => [.. Found(query).OrderByDescending(r => r.Score).Take(6)];

    /// <summary>Semua yang bisa ditemukan tanpa menunggu, untuk Spotlight: juga perintah, alamat yang diketik, dan pengaturan sistem.</summary>
    public IReadOnlyList<SearchResult> Everything(string query)
    {
        var found = Found(query);
        if (Command(query) is { } command) found.Add(command);
        if (Direct(query) is { } direct) found.Add(direct);
        foreach (var page in SettingsPages.All)
            if ((page.Everywhere || OperatingSystem.IsWindows()) && SettingsPages.Score(page, query) is > 200 and var score)
                found.Add(new(T(page.Name), T("Pengaturan Windows"), page.Icon, () => Shell.Open("ms-settings:" + page.Address), score - 40) { Kind = ResultKind.Setting });
        return Relevant(found);
    }

    /// <summary>Bila ada yang jelas cocok, yang hanya mirip hurufnya dan pencopot aplikasi tidak ikut tampil.</summary>
    private static List<SearchResult> Relevant(List<SearchResult> found)
    {
        const int noise = 500, clear = 500, weak = 300;
        found = [.. found.Select(r => r.Kind == ResultKind.App && StartLayout.IsNoise(r.Title) ? r with { Score = r.Score - noise } : r)];
        return found.Exists(r => r.Score >= clear) ? [.. found.Where(r => r.Score >= weak)] : [.. found.Where(r => r.Score > 0)];
    }

    private List<SearchResult> Found(string query)
    {
        var found = new List<SearchResult>();
        if (Calculator.Evaluate(query, Culture) is { } value)
        {
            string text = Calculator.Format(value, Culture);
            found.Add(new("= " + text, T("Enter untuk menyalin"), "\uE8EF", () => app.Shelf.Copy(text), 2000) { Kind = ResultKind.Answer });
        }
        if (Exchange(query) is { } money) found.Add(money);
        if (SearchRank.Score(T("Salin teks dari layar"), query) is > 150 and var read) found.Add(new(T("Salin teks dari layar"), T("Tanpa internet"), "\uE8D2", () => _ = app.Capture.TextAsync(), read) { Kind = ResultKind.Command });
        foreach (var x in _apps)
            if (SearchRank.Score(x.Name, query) is > 0 and var score) found.Add(new(x.Name, T("Aplikasi"), "\uE71D", () => Shell.Open(x.Target), score + 20, x.Target) { Kind = ResultKind.App, App = x, File = x.Path });
        foreach (var id in Enum.GetValues<NotchPage>())
        {
            var page = PageCatalog.Get(id);
            if (id != NotchPage.Search && SearchRank.Score(T(page.Title), query) is > 150 and var score)
                found.Add(new(T(page.Title), T("Halaman KCG Notch"), page.Icon, () => app.OpenPage(id), score, StaysOpen: true) { Kind = ResultKind.Page });
        }
        foreach (string section in SettingsWindow.SectionTitles)
            if (SearchRank.Score(T(section), query) is > 150 and var score)
                found.Add(new(T(section), T("Pengaturan KCG Notch"), "\uE713", () => app.OpenSettings(section), score - 60) { Kind = ResultKind.Page });
        return found;
    }

    /// <summary>Konversi mata uang, atau keterangan selama kursnya diambil.</summary>
    private SearchResult? Exchange(string query)
    {
        var s = app.Settings.Current;
        if (!s.CurrencyOnline || Currency.Parse(query, Culture) is not { } ask) return null;
        app.Rates.Ensure();
        if (app.Rates.Rates is not { } rates)
            return new(app.Rates.HasFailed ? T("Kurs belum bisa diambil") : T("Mengambil kurs…"), app.Rates.HasFailed ? T("Periksa koneksi internet.") : "exchangerate-api.com", "\uE8C7", () => { }, 2000, StaysOpen: true) { Kind = ResultKind.Answer, Waits = true };
        string home = s.CurrencyHome.Length > 0 ? s.CurrencyHome : Currency.Local(Culture);
        string from = ask.From.Length > 0 ? ask.From : home, to = ask.To.Length > 0 ? ask.To : from != home ? home : home == "USD" ? "EUR" : "USD";
        decimal? value;
        try { value = from == to ? null : rates.Convert(ask.Amount, from, to); }
        catch (OverflowException) { return null; }
        if (value is not { } result) return null;
        string text = Currency.Format(result, to, Culture);
        return new("= " + text, T("Kurs {0} dari exchangerate-api.com. Enter untuk menyalin", L.Date(rates.At.LocalDateTime, "d MMM")), "\uE8C7", () => app.Shelf.Copy(text), 2000) { Kind = ResultKind.Answer };
    }

    /// <summary>Perintah yang diketik: tugas, pengingat, timer, atau catatan.</summary>
    private SearchResult? Command(string query)
    {
        if (QuickCommand.Read(query) is not { } ask) return null;
        var now = DateTime.Now;
        switch (ask.Kind)
        {
            case CommandKind.Timer:
                if (QuickText.Length(ask.Text) is not { } length) return Hint(T("Timer"), T("Tulis lamanya, misalnya: timer 10 menit"), "\uE916");
                return Order(T("Mulai timer {0}", TimerService.Minutes(length)), T("Selesai pukul {0}", L.Clock(now + length)), "\uE916", T("Timer dimulai"),
                    () => app.Timers.Change((s, t) => { s.Timer.Reset(); s.Timer.Length = Core.Time.Countdown.Clamp(length); s.Timer.Start(t); }));
            case CommandKind.Note:
                return Order(T("Catat: {0}", ask.Text), T("Catatan baru"), "\uE70B", T("Catatan disimpan"), () => app.Notes.Change((b, t) => b.Add(ask.Text, t)));
            case CommandKind.Reminder when QuickText.In(ask.Language).Reminder(ask.Text) is { } reminder:
                return Order(T("Ingatkan: {0}", reminder.Text), Pages.RemindersPage.Describe(Reminder.From(reminder, 0, now)), "\uEA8F", T("Pengingat ditambahkan"), () => app.Reminders.Change((b, t) => b.Add(reminder, t)));
            default:
                // Pengingat yang hanya sekali disimpan sebagai tugas berjam, yang juga memberi tahu saat waktunya tiba.
                var task = QuickText.In(ask.Language).Task(ask.Text, now);
                string schedule = TaskText.Schedule(task, now);
                if (task.Repeat is { } repeat) schedule = $"{schedule} ({repeat.Text})";
                if (ask.Kind == CommandKind.Task) return Order(T("Tambah tugas: {0}", task.Title), schedule.Length > 0 ? schedule : T("Tanpa jadwal"), "\uE9D5", T("Tugas ditambahkan"), () => app.Tasks.Change((b, t) => b.Add(task, t)));
                return task.When is null ? Hint(T("Ingatkan: {0}", task.Title), T("Tulis waktunya, misalnya: besok jam 8"), "\uEA8F")
                    : Order(T("Ingatkan: {0}", task.Title), schedule, "\uEA8F", T("Pengingat ditambahkan"), () => app.Tasks.Change((b, t) => b.Add(task, t)));
        }

        SearchResult Order(string title, string detail, string glyph, string done, Action run) => new(title, detail, glyph, () => { run(); app.Hud.Show(new(glyph, done)); }, 700) { Kind = ResultKind.Command };
        static SearchResult Hint(string title, string detail, string glyph) => new(title, detail, glyph, () => { }, 700, StaysOpen: true) { Kind = ResultKind.Command, Waits = true };
    }

    /// <summary>Alamat situs atau folder yang diketik langsung.</summary>
    private static SearchResult? Direct(string query)
    {
        if (WebAddress.Read(query) is { } address) return new(query, T("Buka situs ini"), "\uE774", () => Shell.Open(address), 1500) { Kind = ResultKind.Answer };
        query = query.Trim('"');
        // Alamat jaringan tidak diperiksa, karena menunggunya bisa menahan ketikan.
        if (query.StartsWith(@"\\", StringComparison.Ordinal) || !Path.IsPathFullyQualified(query) || !Path.Exists(query)) return null;
        string name = Path.GetFileName(Path.TrimEndingDirectorySeparator(query));
        return new(name.Length > 0 ? name : query, query, "\uE8B7", () => Shell.Open(query), 1500, query) { Kind = Directory.Exists(query) ? ResultKind.Folder : ResultKind.File, File = query };
    }

    public Task<IReadOnlyList<SearchResult>> FilesAsync(string query, int limit = 8) => Task.Run<IReadOnlyList<SearchResult>>(() =>
        [.. (SampleFiles ?? FileSearch.Find(query, limit)).Where(path => !path.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase))
            .Select(path => new SearchResult(Path.GetFileName(path), Path.GetDirectoryName(path) ?? "", "\uE8A5", () => Shell.Open(path), Math.Max(100, SearchRank.Score(Path.GetFileName(path), query) - 40), path)
                { Kind = !path.StartsWith(@"\\", StringComparison.Ordinal) && Directory.Exists(path) ? ResultKind.Folder : ResultKind.File, File = path })]);

    /// <summary>Baris tetap di akhir hasil: tanya AI bila kuncinya ada, lalu cari di web.</summary>
    public IEnumerable<SearchResult> Elsewhere(string query)
    {
        if (query.Contains(' ') && app.Chat.IsReady)
            yield return new(T("Tanya {0}: \"{1}\"", app.Chat.Provider.Name, query), app.Chat.Model.Name, "\uE8F2", () => { app.OpenPage(NotchPage.Chat); app.Chat.Ask(query); }, 0, StaysOpen: true);
        yield return Web(query);
    }

    private static SearchResult Web(string query) =>
        new(T("Cari \"{0}\" di web", query), "google.com", "\uE774", () => Shell.Open("https://www.google.com/search?q=" + Uri.EscapeDataString(query)), 0);
}
