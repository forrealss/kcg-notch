using System.Globalization;
using System.Text.Json;
using Lekuk.Core;
using Lekuk.Core.Daily;

namespace Lekuk.Tests;

/// <summary>Kalimat contoh setiap bahasa di Data/kalimat.*.json dibaca dengan "sekarang" Kamis, 24 Desember 2026 pukul 14.05.</summary>
[Collection("Bahasa")]
public class SentenceTests : IDisposable
{
    private static readonly DateTime Now = new(2026, 12, 24, 14, 5, 0);
    private static string Data(string code) => Path.Combine(AppContext.BaseDirectory, "Data", $"kalimat.{code}.json");

    public static TheoryData<string> Languages => [.. L.All.Select(l => l.Code).Where(c => QuickWords.Load(c) is not null)];

    public void Dispose() => L.Use(AppLanguage.Indonesian, CultureInfo.GetCultureInfo("en-US"));

    private static void Use(string code) => L.Use(L.All.First(l => l.Code == code).Id, CultureInfo.GetCultureInfo("en-US"));

    [Theory]
    [MemberData(nameof(Languages))]
    public void Kalimat_biasa_terbaca(string code)
    {
        Use(code);
        var wrong = new List<string>();
        foreach (var x in JsonDocument.Parse(File.ReadAllText(Data(code))).RootElement.EnumerateArray())
        {
            string? Read(string name) => x.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;
            int Whole(string name) => x.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.Number ? v.GetInt32() : 0;
            string text = Read("text")!, actual, expected;
            switch (Read("type"))
            {
                case "task":
                    var task = QuickText.Task(text, Now);
                    (expected, actual) = ($"{Read("title")}|{Read("start")}|{Read("due")}|{Read("repeat")}", $"{task.Title}|{Show(task.Start, task.AllDay)}|{Show(task.Due, task.AllDay)}|{task.Repeat?.Text}");
                    break;
                case "reminder":
                    var reminder = QuickText.Reminder(text);
                    expected = Read("title") is null ? "tidak ada" : $"{Read("title")}|{Whole("every")} menit|{Whole("months")} bulan|hari {Read("days")}|tanggal {Whole("date")}|{Read("at")}";
                    // Aturannya diuraikan lagi: beberapa hari atau pekan sekali menjadi menit, sisanya bulan, hari, atau tanggal.
                    var (unit, step, days, date) = reminder?.Repeat ?? new Repeat(RepeatUnit.Day, 0);
                    int span = unit == RepeatUnit.Day ? step * 1440 : unit == RepeatUnit.Week && days == 0 ? step * 10080 : 0;
                    actual = reminder is null ? "tidak ada" : $"{reminder.Text}|{reminder.EveryMinutes + span} menit|{(unit == RepeatUnit.Month && date == 0 ? step : 0)} bulan|hari {Days(days)}|tanggal {date}|"
                        + string.Join(", ", Reminder.From(reminder, 0, Now).Times.Select(t => t.ToString("HH:mm", CultureInfo.InvariantCulture)));
                    break;
                default:
                    var money = QuickText.Money(text, x.TryGetProperty("decimals", out var decimals) ? decimals.GetInt32() : 2);
                    expected = x.TryGetProperty("amount", out var amount) ? $"{Number(amount.GetDecimal())}|{Read("category")}|{Read("note")}" : "tidak ada";
                    actual = money is null ? "tidak ada" : $"{Number(money.Amount)}|{money.Category}|{money.Note}";
                    break;
            }
            if (expected != actual) wrong.Add($"{text}\n    harus {expected}\n    dapat {actual}");
        }
        Assert.True(wrong.Count == 0, string.Join('\n', wrong));
        static string? Show(DateTime? t, bool day) => t?.ToString(day ? "yyyy-MM-dd" : "yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);
        static string Number(decimal n) => n.ToString("0.###", CultureInfo.InvariantCulture);
        // 1 = Senin sampai 7 = Minggu
        static string Days(int mask) => string.Concat(Enumerable.Range(1, 7).Where(d => (mask >> d % 7 & 1) == 1));
    }

    [Theory]
    [MemberData(nameof(Languages))]
    public void Tanggal_dan_hari_yang_ditulis_Lekuk_bisa_dibaca_lagi(string code)
    {
        Use(code);
        for (int month = 1; month <= 12; month++)
        {
            var due = new DateTime(2027, month, 15, 9, 30, 0);
            foreach (var (start, end, allDay) in new[]
            {
                ((DateTime?)null, (DateTime?)due.Date, true), (null, due, false), (due, null, false), (due, due.AddMinutes(75), false), (due, due.AddHours(16.5), false), (due.AddHours(12.5), due.AddHours(16.5), false),
                (due.Date, due.Date.AddDays(20), true), (due.Date, null, true), (due, due.AddDays(20).AddHours(1), false),
            })
            {
                var item = new TaskItem(1, "Abc", start, end, allDay, Now, null, Now, null);
                Assert.Equal(new QuickTask("Abc", start, end, allDay), QuickText.Task(TaskText.Editable(item), Now));
            }
        }
        for (var day = Now.Date.AddDays(1); day <= Now.Date.AddDays(7); day = day.AddDays(1))
            Assert.Equal(new QuickTask("Abc", null, day, true), QuickText.Task("Abc " + day.ToString("dddd", L.Culture), Now));
    }

    /// <summary>Kalimat dibaca di setiap ketikan, jadi yang setengah jadi atau tidak masuk akal pun tidak boleh menggagalkan apa-apa.</summary>
    [Theory]
    [MemberData(nameof(Languages))]
    public void Kalimat_acak_tidak_pernah_menggagalkan(string code)
    {
        Use(code);
        var random = new Random(24122026);
        string[] odd = ["1", "12", "31", "29", "24", "00", "99", "2027", "1/2", "31.12", "29.02.2027", "2027-02-30", "9.30", "25:61", "24:00", "0930", "-", "–", ",", ".", "(", ")", "/", ":", "@", "+", "%", "1.000", "0,5", "99999999999999999999", "\u200f", "İ"];
        string[] words = [.. new[] { code, "en" }.SelectMany(c => JsonDocument.Parse(File.ReadAllText(Data(c))).RootElement.EnumerateArray().SelectMany(x => x.GetProperty("text").GetString()!.Split(' '))).Concat(odd).Distinct()];
        DateTime[] nows = [Now, new(2027, 1, 31, 23, 59, 59), new(2028, 2, 29), new(2026, 12, 31, 23, 0, 0), new(2027, 2, 28, 6, 30, 0)];
        for (int i = 0; i < 3000; i++)
        {
            string text = string.Join(' ', Enumerable.Range(0, random.Next(1, 12)).Select(_ => words[random.Next(words.Length)]));
            var now = nows[random.Next(nows.Length)];
            var task = QuickText.Task(text, now);
            Assert.False(task.Start > task.Due, $"{text}: selesai sebelum mulai");
            Assert.DoesNotContain('\u0001', task.Title);
            QuickText.TaskOn(text, now.Date.AddDays(40), now);
            QuickText.Money(text, 3);
            if (QuickText.Reminder(text) is not { } reminder) continue;
            var item = Reminder.From(reminder, 1, now);
            Assert.True(item.Next() > now, $"{text}: berikutnya {item.Next()}");
            Assert.NotEmpty(ReminderBook.Interval(item.Rang(now.AddDays(40))));
        }
    }

    [Fact]
    public void Jam_dengan_zona_waktu_diubah_ke_waktu_setempat()
    {
        Use("id");
        var here = TimeZoneInfo.Local.GetUtcOffset(new DateTime(2026, 12, 25));
        Assert.Equal(new QuickTask("Rapat", null, new DateTime(2026, 12, 25, 19, 0, 0) + here - TimeSpan.FromHours(7)), QuickText.Task("rapat besok pukul 19.00 WIB", Now));
        Assert.Equal(new QuickTask("Rapat", null, new DateTime(2026, 12, 25, 10, 0, 0) + here - TimeSpan.FromHours(9)), QuickText.Task("rapat besok jam 10 pagi wit", Now));
    }

    [Theory]
    [InlineData("en", "en-US", "Thursday, December 24", "Dec 24", "$1,250.50")]
    [InlineData("en", "en-GB", "Thursday, 24 December", "24 Dec", "$1,250.50")]
    [InlineData("id", "id-ID", "Kamis, 24 Desember", "24 Des", "$1.250,50")]
    [InlineData("pl", "pl-PL", "czwartek, 24 grudnia", "24 gru", "1\u00A0250,50\u00A0$")]
    public void Tanggal_dan_uang_mengikuti_kebiasaan_bahasanya(string code, string region, string day, string shortDay, string money)
    {
        L.Use(L.All.First(l => l.Code == code).Id, CultureInfo.GetCultureInfo("en-US"), CultureInfo.GetCultureInfo(region));
        Assert.Equal((day, shortDay, money), (L.Date(Now, "dddd, d MMMM"), L.Date(Now, "d MMM"), MoneyBook.Format(1250.5m, "$")));
    }

    [Fact]
    public void Tanggal_selalu_Masehi()
    {
        L.Use(AppLanguage.Arabic, CultureInfo.GetCultureInfo("ar-SA"), CultureInfo.GetCultureInfo("ar-SA"));
        Assert.Equal("2026", Now.ToString("yyyy", L.Culture));
        Assert.Equal("20261224", Now.ToString("yyyyMMdd", L.Gregorian(CultureInfo.GetCultureInfo("th-TH"))));
    }

    [Theory]
    [InlineData("ID", "Rp", DayOfWeek.Monday, PrayerMethod.Kemenag, false)]
    [InlineData("MY", "RM", DayOfWeek.Monday, PrayerMethod.Jakim, false)]
    [InlineData("US", "$", DayOfWeek.Sunday, PrayerMethod.NorthAmerica, true)]
    [InlineData("PL", "zł", DayOfWeek.Monday, PrayerMethod.MuslimWorldLeague, false)]
    [InlineData("TR", "₺", DayOfWeek.Monday, PrayerMethod.Turkey, false)]
    [InlineData("??", "Rp", DayOfWeek.Monday, PrayerMethod.Kemenag, false)] // tidak dikenal: bawaannya tetap
    public void Nilai_awal_mengikuti_negaranya(string country, string currency, DayOfWeek week, PrayerMethod prayer, bool fahrenheit)
    {
        var s = new AppSettings();
        HomeCountry.Apply(s, country);
        Assert.Equal((currency, week, prayer, fahrenheit), (s.Currency, s.WeekStart, s.PrayerMethod, s.Fahrenheit));
        Assert.Equal(currency, s.Clone().Currency);
    }

    [Fact]
    public void Kalender_hari_libur_menurut_negara()
    {
        Assert.Contains("id.indonesian%23holiday", HomeCountry.Holidays("ID"));
        Assert.Null(HomeCountry.Holidays("AQ"));
        Assert.Equal("Indonesia", HomeCountry.Name("ID"));
    }
}
