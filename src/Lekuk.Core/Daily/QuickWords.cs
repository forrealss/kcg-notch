using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Lekuk.Core.Daily;

/// <summary>
/// Kata-kata satu bahasa untuk membaca jadwal, pengulangan, dan uang dari kalimat biasa, disimpan di Bahasa/kata.*.json.
/// Setiap isinya potongan regex tanpa memedulikan huruf besar.
/// </summary>
public sealed class QuickWords
{
    // Hari yang dekat
    public string[] Today { get; set; } = [];
    public string[] Tomorrow { get; set; } = [];
    public string[] AfterTomorrow { get; set; } = [];
    public string[] NextWeek { get; set; } = [];
    public string[] NextMonth { get; set; } = [];
    public string[] Weekend { get; set; } = [];
    public string[] NextWeekend { get; set; } = [];
    /// <summary>Hari terakhir bulan ini: "akhir bulan".</summary>
    public string[] MonthEnd { get; set; } = [];

    // Bagian hari: sekitar 08.00, 13.00, 16.00, dan 19.00
    public string[] Morning { get; set; } = [];
    public string[] Noon { get; set; } = [];
    public string[] Afternoon { get; set; } = [];
    public string[] Night { get; set; } = [];
    public string[] Tonight { get; set; } = [];
    /// <summary>Bagian hari ini, dengan {p} sebagai tempat bagian harinya: "nanti {p}", "this {p}".</summary>
    public string[] ThisPart { get; set; } = [];
    /// <summary>Kata di antara hari atau jam dan bagian harinya: "in the", "por la".</summary>
    public string[] PartLink { get; set; } = [];
    /// <summary>Bagian hari boleh ditulis di depan hari atau jamnya: "akşam 8'de".</summary>
    public bool PartFirst { get; set; }
    /// <summary>Malam sebelum hari yang disebut: "malam minggu".</summary>
    public string[] Eve { get; set; } = [];
    /// <summary>Kata di judul yang menunjukkan jam kira-kira, supaya "makan malam jam 7" berarti 19.00.</summary>
    public Dictionary<string, int> Hints { get; set; } = [];

    // Hari dan tanggal
    /// <summary>Tujuh isi, mulai Senin.</summary>
    public string[] Weekdays { get; set; } = [];
    /// <summary>Singkatan yang juga berarti lain, seperti "sun": hanya dibaca setelah "on" atau sebelum jam dan tanggal. Tidak ikut dipakai bahasa lain.</summary>
    public string[] ShortDays { get; set; } = [];
    public string[] DayLead { get; set; } = [];
    public string[] DayTail { get; set; } = [];
    /// <summary>Di depan atau di belakang nama hari, berarti harinya di pekan depan: "next Friday", "Jumat depan".</summary>
    public string[] NextDay { get; set; } = [];
    /// <summary>Dua belas isi, mulai Januari.</summary>
    public string[] Months { get; set; } = [];
    /// <summary>Bulan boleh di depan: "Dec 25".</summary>
    public bool MonthFirst { get; set; }
    /// <summary>Nama bulan yang boleh di depan bila bahasanya sendiri tidak begitu: nama Inggris lengkap saja, karena "mar 29" di Spanyol berarti Selasa.</summary>
    [JsonIgnore] public string[] FrontMonths { get; set; } = [];
    /// <summary>Tanggal yang ditulis dengan kata, hanya bersama nama bulannya: "doce de enero".</summary>
    public Dictionary<string, int> DayWords { get; set; } = [];
    /// <summary>Akhiran yang menempel pada angka tanggal: "25-го", "3hb".</summary>
    public string[] DayEnding { get; set; } = [];
    /// <summary>Kata setelah tahun: "г.", "r.".</summary>
    public string[] YearTail { get; set; } = [];
    /// <summary>"25.12" berarti tanggal, bukan jam.</summary>
    public bool DotDates { get; set; }
    public string[] DateLead { get; set; } = [];
    public string[] DateLink { get; set; } = [];
    /// <summary>Tanggal tanpa bulan, dengan {d} sebagai tempat angkanya: "tgl {d}".</summary>
    public string[] DayNumber { get; set; } = [];

    // Angka yang ditulis dengan kata
    /// <summary>Untuk jarak waktu, banyaknya, dan uang: "dua" 2, "lima belas" 15.</summary>
    public Dictionary<string, int> Numbers { get; set; } = [];
    /// <summary>Untuk jam, bila bentuknya lain dari <see cref="Numbers"/>: "восьми" 8.</summary>
    public Dictionary<string, int> Hours { get; set; } = [];
    /// <summary>Satuan barang setelah angka, supaya "1/2 kg" bukan tanggal dan "2 orang" bukan jam.</summary>
    public string[] Measure { get; set; } = [];

    // Jam
    public string[] At { get; set; } = [];
    /// <summary>Kata yang selalu diikuti jam, tidak pernah tanggal, supaya "в 23.10" bukan 23 Oktober.</summary>
    public string[] AtClock { get; set; } = [];
    /// <summary>Jam dengan menit berarti persis seperti tertulis: "в 4:20" adalah dini hari.</summary>
    public bool WrittenClock { get; set; }
    /// <summary>Di antara jam dan menit; bawaannya titik atau titik dua.</summary>
    public string[] ClockSeparator { get; set; } = [];
    /// <summary>Kata setelah jam yang tidak menandakan apa-apa: "часов".</summary>
    public string[] ClockTail { get; set; } = [];
    /// <summary>Akhiran yang sudah cukup menandakan jam: "10h", "10'da".</summary>
    public string[] ClockMark { get; set; } = [];
    /// <summary>Zona waktu setelah jam, dalam jam dari UTC: "wib" 7. Jamnya diubah ke waktu setempat.</summary>
    public Dictionary<string, int> Zones { get; set; } = [];
    public string[] Am { get; set; } = [];
    public string[] Pm { get; set; } = [];
    /// <summary>"setengah 8" berarti 7.30.</summary>
    public string[] HalfTo { get; set; } = [];
    /// <summary>"half past 8" berarti 8.30.</summary>
    public string[] HalfPast { get; set; } = [];
    /// <summary>"8 y media" berarti 8.30.</summary>
    public string[] HalfAfter { get; set; } = [];
    /// <summary>Tambahan menit di depan jamnya: "quarter to" -15. Dengan {m}, menitnya ikut ditulis dan nilainya 1 atau -1: "{m} past" 1.</summary>
    public Dictionary<string, int> BeforeHour { get; set; } = [];
    /// <summary>Tambahan menit di belakang jamnya: "kurang seperempat" -15, "lewat {m}" 1.</summary>
    public Dictionary<string, int> AfterHour { get; set; } = [];
    /// <summary>Saat yang punya nama, dalam jam: tengah hari 12, tengah malam 24. Mulai 100 dibaca sebagai jam dan menit: 1230.</summary>
    public Dictionary<string, int> Moments { get; set; } = [];
    public string[] RangeLead { get; set; } = [];
    public string[] To { get; set; } = [];
    public string[] And { get; set; } = [];

    // Jarak waktu
    public string[] Minute { get; set; } = [];
    public string[] Hour { get; set; } = [];
    public string[] Day { get; set; } = [];
    public string[] Week { get; set; } = [];
    public string[] Month { get; set; } = [];
    public string[] Year { get; set; } = [];
    /// <summary>Jarak tanpa angka, dalam menit: "setengah jam" 30.</summary>
    public Dictionary<string, int> Spans { get; set; } = [];
    /// <summary>Jarak tanpa angka, dalam bulan: "sebulan" 1, "setahun" 12.</summary>
    public Dictionary<string, int> MonthSpans { get; set; } = [];
    public string[] In { get; set; } = [];
    public string[] Later { get; set; } = [];
    /// <summary>Lamanya, setelah waktunya: "besok jam 10 selama 2 jam".</summary>
    public string[] Lasting { get; set; } = [];

    // Peran waktunya. Hanya dibaca bila menempel pada waktunya, supaya kata yang sama di judul tetap utuh.
    /// <summary>Kata biasa untuk menulis waktu mulai: "mulai", "from".</summary>
    public string StartText { get; set; } = "";
    public string[] From { get; set; } = [];
    public string[] FromAfter { get; set; } = [];
    /// <summary>Seperti <see cref="From"/>, juga dibaca di awal kalimat: "mulai kerja besok".</summary>
    public string[] Begin { get; set; } = [];
    public string[] By { get; set; } = [];
    public string[] ByAfter { get; set; } = [];
    public string[] Loose { get; set; } = [];
    /// <summary>Pembuka kalimat yang bukan bagian judulnya: "ingatkan saya untuk", "remind me to".</summary>
    public string[] Opening { get; set; } = [];

    // Pengulangan
    public string[] Daily { get; set; } = [];
    public string[] Every { get; set; } = [];
    public string[] EveryTail { get; set; } = [];
    /// <summary>Kata di depan nama hari yang sudah berarti sepekan sekali: "los lunes", "по пятницам".</summary>
    public string[] Weekly { get; set; } = [];
    /// <summary>Hari tertentu setiap pekan selain "setiap {d}", dengan {d} sebagai tempat nama harinya: "on {d}s", atau {r} untuk rentang seperti "senin-jumat".</summary>
    public string[] EveryDays { get; set; } = [];
    public string[] EveryWorkday { get; set; } = [];
    public string[] EveryWeekend { get; set; } = [];
    /// <summary>Tanggal tertentu setiap bulan, dengan {d} sebagai tempat angkanya; tanpa {d} berarti hari terakhir.</summary>
    public string[] EveryDate { get; set; } = [];
    /// <summary>Berapa kali sehari: "twice a day" 2. Dengan {n}, angkanya ikut ditulis dan nilainya 0.</summary>
    public Dictionary<string, int> TimesADay { get; set; } = [];
    /// <summary>Pengulangan yang tidak memakai "setiap", dalam menit: "hourly" 60, "every other day" 2880.</summary>
    public Dictionary<string, int> Repeats { get; set; } = [];
    /// <summary>Seperti <see cref="Repeats"/>, dalam bulan: "monthly" 1.</summary>
    public Dictionary<string, int> RepeatMonths { get; set; } = [];

    // Uang
    public string[] Thousand { get; set; } = [];
    public string[] Million { get; set; } = [];
    public string[] Billion { get; set; } = [];
    /// <summary>Jumlah tanpa angka: "sejuta" 1000000.</summary>
    public Dictionary<string, int> Sums { get; set; } = [];
    public string[] Currency { get; set; } = [];
    /// <summary>Pecahan perseratus: "sen", "cents".</summary>
    public string[] Cents { get; set; } = [];
    /// <summary>Harga satuan: "2 kopi @15rb".</summary>
    public string[] Each { get; set; } = [];
    /// <summary>Kata di antara jumlah dan keterangannya: "untuk", "for".</summary>
    public string[] MoneyLink { get; set; } = [];
    public string[] Income { get; set; } = [];
    /// <summary>Untuk hitungan di kotak cari: "dari" pada "15% dari 80".</summary>
    public string[] Of { get; set; } = [];
    /// <summary>Kategori bawaan, dengan nama Indonesianya sebagai kunci. Yang lebih dulu disebut menang.</summary>
    public Dictionary<string, string[]> Categories { get; set; } = [];

    /// <summary>Kata Inggris yang tidak ikut ditambahkan karena berarti lain di bahasa ini: "to" di Polandia.</summary>
    public string[] Without { get; set; } = [];

    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web);

    /// <summary>Kata bahasa ini ditambah kata Inggris, yang sering tercampur dalam bahasa apa pun.</summary>
    public static QuickWords For(string code) => Load(code) is { } own && code != "en" ? own.With(Load("en")!) : Load("en")!;

    public static QuickWords? Load(string code)
    {
        using var stream = typeof(QuickWords).Assembly.GetManifestResourceStream($"Lekuk.Core.Bahasa.kata.{code}.json");
        return stream is null ? null : JsonSerializer.Deserialize<QuickWords>(stream, Options);
    }

    public static QuickWords Parse(string json) => JsonSerializer.Deserialize<QuickWords>(json, Options) ?? new();

    public QuickWords With(QuickWords other)
    {
        var all = new QuickWords();
        foreach (var p in typeof(QuickWords).GetProperties(BindingFlags.Public | BindingFlags.Instance))
            p.SetValue(all, (p.GetValue(this), p.GetValue(other)) switch
            {
                (var a, _) when p.Name is nameof(ShortDays) or nameof(Without) => a,
                (string[] a, string[] b) when p.Name is nameof(Weekdays) or nameof(Months) => a.Length == 0 ? b : a.Zip(b, (x, y) => $"{x}|{y}").ToArray(),
                (string[] a, string[] b) => a.Concat(b.Except(Without)).Distinct().ToArray(),
                (Dictionary<string, int> a, Dictionary<string, int> b) => a.Concat(b.Where(x => !a.ContainsKey(x.Key) && !Without.Contains(x.Key))).ToDictionary(),
                (Dictionary<string, string[]> a, Dictionary<string, string[]> b) => a.Keys.Union(b.Keys).ToDictionary(k => k, k => a.GetValueOrDefault(k, []).Concat(b.GetValueOrDefault(k, [])).ToArray()),
                var (a, _) => a,
            });
        all.FrontMonths = [.. other.Months.Select(m => m.Split('|')[0])];
        return all;
    }
}
