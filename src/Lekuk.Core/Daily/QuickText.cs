namespace Lekuk.Core.Daily;

/// <param name="Repeat">Aturan pengulangannya; jadwalnya adalah kejadian yang pertama.</param>
public sealed record QuickTask(string Title, DateTime? Start = null, DateTime? Due = null, bool AllDay = false, Repeat? Repeat = null)
{
    public DateTime? When => Start ?? Due;
}

/// <param name="EveryMinutes">Jarak pengulangan; nol bila jamnya tetap.</param>
/// <param name="At">Jam tetap, setiap hari atau menurut <paramref name="Repeat"/>.</param>
/// <param name="Others">Jam lain pada hari yang sama, sesudah <paramref name="At"/>.</param>
public sealed record QuickReminder(string Text, int EveryMinutes, TimeOnly? At, Repeat? Repeat = null, TimeOnly[]? Others = null);

public sealed record QuickMoney(decimal Amount, string Category, string Note);

/// <summary>Membaca jadwal, pengulangan, dan uang dari kalimat biasa dalam bahasa tampilan atau bahasa Inggris.</summary>
public static class QuickText
{
    private static QuickGrammar? _grammar;
    private static readonly System.Collections.Concurrent.ConcurrentDictionary<string, QuickGrammar> _others = new();

    private static QuickGrammar Grammar =>
        _grammar is { } g && g.Code == Current.Code && g.Culture.Name == Culture.Name ? g : _grammar = new(QuickWords.For(Current.Code), Current.Code, Culture);

    /// <summary>Menyusun polanya di latar, supaya huruf pertama yang diketik tidak tersendat.</summary>
    public static void Warm()
    {
        if (_grammar is null) System.Threading.Tasks.Task.Run(() => (Grammar.Task("a", DateTime.UnixEpoch), Grammar.Reminder("a"), Grammar.Money("a")));
    }

    /// <summary>Kata untuk menulis waktu mulai yang bisa dibaca kembali.</summary>
    public static string StartWord => Grammar.StartWord;

    /// <summary>Tugas yang ditulis di halaman kalender; tanpa tanggal berarti tanggal yang sedang dipilih.</summary>
    public static QuickTask TaskOn(string text, DateTime day, DateTime now)
    {
        if (day.Date != now.Date && !Grammar.HasDate(text, now) && Grammar.Repeats(text)) return Task(text, day.Date);
        if (day.Date == now.Date || Grammar.HasDate(text, now)) return Task(text, now) is { Start: null, Due: null } plain ? plain with { Due = day.Date, AllDay = true } : Task(text, now);
        var task = Task(text, day.Date.AddSeconds(-1));
        return task is { Start: null, Due: null } ? task with { Due = day.Date, AllDay = true } : task;
    }

    /// <summary>Contoh: "rapat besok jam 10 sampai 11", "bayar pajak 28 des", "angkat jemuran 10 menit lagi", "buang sampah setiap senin dan kamis".</summary>
    public static QuickTask Task(string text, DateTime now) => Grammar.Task(text, now);

    /// <summary>Contoh: "minum obat setiap 2 jam", "jurnal setiap hari 21.00", "futsal setiap rabu jam 7 malam".</summary>
    /// <returns>Null bila kalimatnya tidak memuat pengulangan.</returns>
    public static QuickReminder? Reminder(string text) => Grammar.Reminder(text);

    /// <summary>Contoh: "10 menit", "1 jam 30 menit", "25". Paling lama sehari.</summary>
    public static TimeSpan? Length(string text) => Grammar.Length(text) ?? L.Available.Where(l => l.Code != Current.Code).Select(l => In(l.Code).Length(text)).FirstOrDefault(t => t is not null);

    /// <summary>Pembaca untuk bahasa lain, misalnya kalimat Indonesia di tampilan berbahasa Inggris. Urutan tanggalnya tetap menurut wilayah pengguna.</summary>
    /// <param name="code">Kosong berarti bahasa tampilan.</param>
    public static QuickGrammar In(string code)
    {
        if (code.Length == 0 || code == Current.Code) return Grammar;
        if (!_others.TryGetValue(code, out var other)) _others[code] = other = new(QuickWords.For(code), code, System.Globalization.CultureInfo.GetCultureInfo(code));
        return other;
    }

    /// <summary>Contoh: "kopi 25rb", "+5jt gaji", "makan siang 32.000 #kantor". Pengeluaran bernilai negatif.</summary>
    /// <param name="decimals">Banyaknya angka di belakang koma pada mata uangnya; di Kuwait "1.250" berarti satu seperempat dinar.</param>
    public static QuickMoney? Money(string text, int decimals = 2) => Grammar.Money(text, decimals);
}
