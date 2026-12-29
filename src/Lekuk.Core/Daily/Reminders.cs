using System.Text.Json.Serialization;

namespace Lekuk.Core.Daily;

/// <param name="EveryMinutes">Jarak pengulangan, dipakai bila <paramref name="At"/> kosong.</param>
/// <param name="At">Jam tetap, setiap hari atau menurut <paramref name="Repeat"/>.</param>
/// <param name="Last">Bunyi terakhir, atau saat dibuat.</param>
/// <param name="Others">Jam lain pada hari yang sama, sesudah <paramref name="At"/>.</param>
public sealed record Reminder(int Id, string Text, int EveryMinutes, TimeOnly? At, DateTime Last, bool Enabled = true, string? Image = null, Repeat? Repeat = null, TimeOnly[]? Others = null)
{
    public static Reminder From(QuickReminder r, int id, DateTime now) => new(id, r.Text, r.EveryMinutes, r.At, now, Repeat: r.Repeat?.From(now), Others: r.Others);

    [JsonIgnore] public IEnumerable<TimeOnly> Times => At is { } at ? [at, .. Others ?? []] : [];

    public DateTime Next() => At is null ? Last.AddMinutes(Math.Max(EveryMinutes, 1)) : Times.Min(Next);

    private DateTime Next(TimeOnly at)
    {
        var today = Last.Date + at.ToTimeSpan();
        if (Repeat is not null) return Repeat.Next(today, Last);
        return today > Last ? today : today.AddDays(1);
    }

    /// <summary>Sudah berbunyi. Jarak pendek dihitung dari saat ini; jarak beberapa hari ke atas tetap pada iramanya walau berbunyinya terlambat.</summary>
    public Reminder Rang(DateTime now)
    {
        if (EveryMinutes < 1440 && Repeat is null or { Every: 1 }) return this with { Last = now };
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

    /// <summary>"Setiap 2 jam", "Setiap hari 08.00, 20.00", atau "Setiap Senin, Kamis, 16.00".</summary>
    public static string Interval(Reminder r)
    {
        var times = r.Times.ToList();
        string clock = times.Count > 4 ? $"{L.Clock(times[0])} - {L.Clock(times[^1])} ({times.Count}×)" : string.Join(", ", times.Select(L.Clock));
        return r.Repeat is { } rule && times.Count > 0 ? $"{rule.Text}, {clock}" : times.Count > 0 ? T("Setiap hari {0}", clock)
            : r.EveryMinutes == 1440 ? T("Setiap hari") : r.EveryMinutes == 60 ? T("Setiap jam")
            : r.EveryMinutes % 1440 == 0 ? T("Setiap {0} hari", r.EveryMinutes / 1440)
            : r.EveryMinutes % 60 == 0 ? T("Setiap {0} jam", r.EveryMinutes / 60) : T("Setiap {0} menit", r.EveryMinutes);
    }
}
