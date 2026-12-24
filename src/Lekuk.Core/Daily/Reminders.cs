using System.Text.Json.Serialization;

namespace Lekuk.Core.Daily;

/// <param name="EveryMinutes">Jarak pengulangan; nol bila hanya jamnya yang tetap.</param>
/// <param name="At">Jam tetap, setiap hari atau pada hari yang ditentukan.</param>
/// <param name="Last">Bunyi terakhir menurut jadwalnya, atau saat dibuat.</param>
/// <param name="EveryMonths">Jarak dalam bulan, menggantikan <paramref name="EveryMinutes"/>.</param>
/// <param name="Weekdays">Hari tertentu setiap pekan, satu bit per <see cref="DayOfWeek"/>.</param>
/// <param name="MonthDay">Tanggal tertentu setiap bulan; bulan yang lebih pendek memakai hari terakhirnya.</param>
/// <param name="Others">Jam lain pada hari yang sama, sesudah <paramref name="At"/>.</param>
public sealed record Reminder(int Id, string Text, int EveryMinutes, TimeOnly? At, DateTime Last, bool Enabled = true, string? Image = null,
    int EveryMonths = 0, int Weekdays = 0, int MonthDay = 0, TimeOnly[]? Others = null)
{
    public static Reminder From(QuickReminder r, int id, DateTime now) => new(id, r.Text, r.EveryMinutes, r.At, now, EveryMonths: r.EveryMonths, Weekdays: r.Weekdays, MonthDay: r.MonthDay, Others: r.Others);

    [JsonIgnore] public IEnumerable<TimeOnly> Times => At is { } at ? [at, .. Others ?? []] : [];

    public DateTime Next()
    {
        if (At is not { } at) return Later(Last);
        // Yang pertama boleh jatuh hari ini juga, asalkan jamnya belum lewat.
        if (EveryMinutes > 0 || EveryMonths > 0) return Last.Date + at.ToTimeSpan() is var today && today > Last ? today : Later(today);
        // Tanggal tertentu paling jauh sebulan lagi.
        for (var day = Last.Date; ; day = day.AddDays(1))
            if (On(day) && Times.Select(t => day + t.ToTimeSpan()).Where(t => t > Last).Order().Cast<DateTime?>().FirstOrDefault() is { } next) return next;
    }

    private DateTime Later(DateTime from) => EveryMonths > 0 ? from.AddMonths(EveryMonths) : from.AddMinutes(Math.Max(EveryMinutes, 1));

    private bool On(DateTime day) => ((Weekdays & 127) == 0 || (Weekdays >> (int)day.DayOfWeek & 1) == 1)
        && (MonthDay <= 0 || day.Day == Math.Min(MonthDay, DateTime.DaysInMonth(day.Year, day.Month)));

    /// <summary>Sudah berbunyi. Jarak pendek dihitung dari saat ini, jarak harian ke atas tetap pada iramanya.</summary>
    public Reminder Rang(DateTime now)
    {
        if (EveryMinutes < 1440 && EveryMonths == 0) return this with { Last = now };
        var item = this with { Last = Next() };
        while (item.Next() is var next && next <= now) item = item with { Last = next };
        return item;
    }
}

public sealed class ReminderBook
{
    public List<Reminder> Items { get; set; } = [];

    public void Add(QuickReminder r, DateTime now) =>
        Items.Add(Reminder.From(r, Items.Count == 0 ? 1 : Items.Max(x => x.Id) + 1, now));

    public void Change(int id, Func<Reminder, Reminder> change) => Items = [.. Items.Select(x => x.Id == id ? change(x) : x)];

    /// <summary>Yang berbunyi sekarang. Setelah laptop tidur lama, masing-masing cukup sekali.</summary>
    public IReadOnlyList<Reminder> Take(DateTime now)
    {
        var due = Items.Where(x => x.Enabled && x.Next() <= now).ToList();
        foreach (var item in due) Change(item.Id, x => x.Rang(now));
        return due;
    }

    [JsonIgnore] public bool HasEnabled => Items.Any(x => x.Enabled);

    /// <summary>"Setiap 2 jam", "Setiap hari 08.00, 20.00", atau "Setiap Senin, Kamis pukul 16.00".</summary>
    public static string Interval(Reminder r)
    {
        string every = (r.Weekdays & 127) is > 0 and not 127 ? T("Setiap {0}", Days(r.Weekdays))
            : r.MonthDay >= 31 ? T("Setiap akhir bulan") : r.MonthDay > 0 ? T("Setiap tanggal {0}", r.MonthDay)
            : r.EveryMonths == 1 ? T("Setiap bulan") : r.EveryMonths == 12 ? T("Setiap tahun") : r.EveryMonths > 0 ? T("Setiap {0} bulan", r.EveryMonths)
            : r.EveryMinutes is 0 or 1440 ? T("Setiap hari") : r.EveryMinutes == 60 ? T("Setiap jam")
            : r.EveryMinutes % 1440 == 0 ? T("Setiap {0} hari", r.EveryMinutes / 1440)
            : r.EveryMinutes % 60 == 0 ? T("Setiap {0} jam", r.EveryMinutes / 60) : T("Setiap {0} menit", r.EveryMinutes);
        var times = r.Times.ToList();
        if (times.Count == 0) return every;
        string clock = times.Count > 4 ? $"{L.Clock(times[0])} - {L.Clock(times[^1])} ({times.Count}×)" : string.Join(", ", times.Select(L.Clock));
        return r is { EveryMinutes: 0, EveryMonths: 0, MonthDay: 0 } && (r.Weekdays & 127) is 0 or 127 ? T("Setiap hari {0}", clock) : T("{0} pukul {1}", every, clock);
    }

    /// <summary>"Senin, Kamis", atau "Senin - Jumat" bila berurutan.</summary>
    private static string Days(int mask)
    {
        var names = Culture.DateTimeFormat.DayNames;
        for (int first = 0; first < 7; first++)
        {
            int length = Enumerable.Range(0, 7).TakeWhile(i => (mask >> (first + i) % 7 & 1) == 1).Count();
            if (length >= 3 && System.Numerics.BitOperations.PopCount((uint)mask & 127) == length && (mask >> (first + 6) % 7 & 1) == 0) return $"{names[first]} - {names[(first + length - 1) % 7]}";
        }
        return string.Join(", ", Enumerable.Range(1, 7).Select(i => i % 7).Where(i => (mask >> i & 1) == 1).Select(i => names[i]));
    }
}
