using System.Text.RegularExpressions;

namespace Lekuk.Core.Daily;

public sealed partial class QuickGrammar
{
    private sealed class ReminderRules
    {
        public readonly Regex EveryDate, EveryWorkday, EveryWeekend, EveryDays, TimesADay, Repeats, Daily, Every, Again, Joint, BareHour, IsWeek, DaysThrough, DaysAnd;
        public readonly Values Times, Minutes, Months;

        public ReminderRules(Pieces p)
        {
            var w = p.W;
            (Times, Minutes, Months) = (new("ta", w.TimesADay), new("rm", w.Repeats), new("ro", w.RepeatMonths));
            // "c/8 horas" menempel pada garis miringnya.
            string every = $@"{Any(w.Every)}(?:\s+|(?<=/)\s*)", again = $@"(?:{every}|{Any(w.Weekly)}\s+)", and = $@"(?:\s*(?:[,/+]|{p.And}{End})\s*)+";
            string names = w.Weekdays.Length == 0 ? Never : "(?:" + string.Join('|', w.Weekdays.Select((x, i) => $"(?<d{i + 1}>{Any(Choices(x).Concat(w.ShortDays.Length > i ? Choices(w.ShortDays[i]) : []))})")) + ")";
            string day = $@"(?<lead>{Any(w.DayLead)}\s+)*(?:(?<eve>{Any(w.Eve)})\s+)?{names}", days = $@"{day}(?:(?:{and}|{p.Range})(?:{again})?{day})*(?:\s+{Any(w.DayTail)})?";

            EveryDate = New($@"{Start}{Any(w.EveryDate.Select(t => t.Replace("{d}", @"(?<d>\d{1,2})")))}{End}");
            EveryWorkday = New($"{Start}{Any(w.EveryWorkday)}{End}");
            EveryWeekend = New($"{Start}{Any(w.EveryWeekend)}{End}");
            EveryDays = New($@"{Start}(?:{again}{days}|{Any(w.EveryDays.Select(t => t.Replace("{d}", days).Replace("{r}", "(?<loose>)" + day + p.Range + day)))}){End}");
            TimesADay = New($@"{Start}{Times.Pattern(fill: t => t.Replace("{n}", $@"(?:(?<n>\d{{1,2}})|{p.Numbers.Pattern()})"))}{End}");
            Repeats = New($"{Start}(?:{Minutes.Pattern()}|{Months.Pattern()}){End}");
            Daily = New($@"{Start}(?:{Any(w.Daily)}|{every}{p.Part()}(?:{and}(?:{every})?{p.Part()})*|{Any(w.Every)}(?=\s+{p.At}\s*\d)){End}");
            Every = New($@"{Start}(?:{every}(?:(?:{p.Number("")})?{p.Unit("")}(?:\s*,?\s*(?:{p.And}\s+)?{p.Number("b")}{p.Unit("b")})?|{p.Span("")})(?:\s+{Any(w.EveryTail)})?|{p.Length}\s+{Any(w.EveryTail)}){End}");
            Again = New(Start + again);
            Joint = New($@"\G[\s{Mark}]*(?:(?:[,;/+]|{p.And}{End})\s*)+");
            BareHour = New($@"{Mark}\s*(?<h>\d{{1,2}})(?![\w.:,/-])");
            IsWeek = New($"^{Any(w.Week)}$");
            (DaysThrough, DaysAnd) = (New($"^{p.Range}"), New($@"^\s*(?:[,/+]|{p.And}{End})"));
        }
    }

    /// <param name="Minutes">Jaraknya dalam menit, bila bukan hari atau tanggal tertentu.</param>
    /// <param name="Times">Berapa kali sehari, bila jamnya tidak ditulis.</param>
    private readonly record struct Often(int Index, int Length, double Minutes = 0, int Months = 0, int Weekdays = 0, int MonthDay = 0, int Times = 0, string Parts = "");

    public QuickReminder? Reminder(string text)
    {
        text = Prepare(text);
        if (FindOften(text, false) is not { } every) return null;
        var rule = RuleOf(every);
        text = Cut(text, every.Index, every.Length);
        string parts = every.Parts;
        if (parts.Length == 0 && _task.PartAfter.Match(text) is { Success: true } beside) (parts, text) = (PartOf(beside).ToString(), Cut(text, beside));

        bool byDay = (every.Weekdays | every.MonthDay) != 0, daily = byDay || every.Minutes == 1440;
        var times = ReadTimes(ref text, parts, every.Minutes is > 0 and < 1440 ? every.Minutes : null, out bool window);
        string title = Capital(Clean(text, out _));
        if (title.Length == 0 || every.Minutes is < 0 or > 1440 * 366 || every.Months > 120) return null;
        if (times.Count == 0 && (byDay || every.Months > 0 || every.Times > 0)) times = every.Times > 1 ? Spread(every.Times) : [new(HourOf('m'), 0)];
        if (times.Count > 0 && (window || daily || rule is not null)) return new(title, 0, times[0], daily && !byDay ? null : rule, times.Count > 1 ? [.. times.Skip(1)] : null);
        return new(title, (int)Math.Round(every.Minutes), null);
    }

    /// <summary>Aturan menurut kalender, atau null bila jaraknya kurang dari sehari atau bukan kelipatannya.</summary>
    private static Repeat? RuleOf(Often every) => every switch
    {
        { Weekdays: not 0 } => new(RepeatUnit.Week, 1, every.Weekdays),
        { MonthDay: not 0 } => new(RepeatUnit.Month, 1, 0, every.MonthDay),
        { Months: > 0 } => every.Months <= 120 ? new(RepeatUnit.Month, every.Months) : null,
        _ when every.Minutes is < 1440 or > 1440 * 120 || every.Minutes % 1440 != 0 => null,
        _ => every.Minutes % 10080 == 0 ? new(RepeatUnit.Week, (int)every.Minutes / 10080) : new(RepeatUnit.Day, (int)every.Minutes / 1440),
    };

    /// <param name="task">Pada tugas, "senin sampai jumat" adalah lamanya, bukan pengulangan, kecuali didahului "setiap".</param>
    private Often? FindOften(string text, bool task)
    {
        // "By the end of the month" pada tugas adalah tenggat sekali saja.
        if (_reminder.EveryDate.Matches(text).FirstOrDefault(m => Stated(m) || !_task.MonthEnd.IsMatch(m.Value)) is { } date)
        {
            int day = date.Groups["d"].Success ? int.Parse(date.Groups["d"].Value) : 31;
            return day is >= 1 and <= 31 ? new(date.Index, date.Length, MonthDay: day) : null;
        }
        // Di sebagian besar negara Arab, hari kerjanya Minggu sampai Kamis.
        if (_reminder.EveryWorkday.Matches(text).FirstOrDefault(Stated) is { } work) return new(work.Index, work.Length, Weekdays: Code == "ar" ? 0b0011111 : 0b0111110);
        if (_reminder.EveryWeekend.Match(text) is { Success: true } weekend) return new(weekend.Index, weekend.Length, Weekdays: Code == "ar" ? 0b1100000 : 0b1000001);
        if (_reminder.EveryDays.Matches(text).FirstOrDefault(m => !m.Groups["loose"].Success || Stated(m)) is { } days)
        {
            var named = Enumerable.Range(1, 7).SelectMany(d => days.Groups["d" + d].Captures.Select(c => (Day: d, From: c.Index, To: c.Index + c.Length, c.Value))).OrderBy(x => x.From).ToList();
            // "setiap minggu" berarti sepekan sekali; harinya ditulis "setiap hari minggu".
            if (named is [var only] && !days.Groups["lead"].Success && _reminder.IsWeek.IsMatch(only.Value)) return new(days.Index, days.Length, 10080);
            int mask = 0;
            for (int i = 0; i < named.Count; i++)
            {
                string between = i > 0 ? text[named[i - 1].To..named[i].From] : "";
                if (between.Length > 0 && !_reminder.DaysAnd.IsMatch(between) && _reminder.DaysThrough.IsMatch(between))
                    for (int d = named[i - 1].Day; d != named[i].Day; d = d % 7 + 1) mask |= 1 << d % 7;
                mask |= 1 << named[i].Day % 7;
            }
            bool eve = days.Groups["eve"].Success;
            return new(days.Index, days.Length, Weekdays: eve ? (mask >> 1 | mask << 6) & 127 : mask, Parts: eve ? "n" : "");
        }
        if (_reminder.TimesADay.Match(text) is { Success: true } often)
        {
            int n = _reminder.Times.Read(often) is > 0 and var fixedCount ? fixedCount : often.Groups["n"].Success ? int.Parse(often.Groups["n"].Value) : _words.Numbers.Read(often) ?? 0;
            return n is >= 1 and <= 12 ? new(often.Index, often.Length, 1440, Times: n) : null;
        }
        if (_reminder.Repeats.Match(text) is { Success: true } other) return new(other.Index, other.Length, _reminder.Minutes.Read(other) ?? 0, _reminder.Months.Read(other) ?? 0);
        if (_reminder.Daily.Match(text) is { Success: true } daily)
        {
            string parts = string.Concat("msan".Where(c => daily.Groups[c switch { 'm' => "mo", 's' => "no", 'a' => "af", _ => "ni" }].Success));
            return new(daily.Index, daily.Length, 1440, Parts: parts);
        }
        if (_reminder.Every.Match(text) is not { Success: true } every) return null;
        var (months, minutes) = _words.ReadLength(every);
        return new(every.Index, every.Length, minutes == 0 && months == 0 ? -1 : minutes, months);

        bool Stated(Match m) => !task || _reminder.Again.IsMatch(m.Value);
    }

    /// <summary>Jam-jam dalam sehari, diurutkan.</summary>
    /// <param name="step">Jarak dalam menit untuk "setiap jam dari 9 sampai 17", yang menjadi jam-jam tetap.</param>
    private List<TimeOnly> ReadTimes(ref string text, string parts, double? step, out bool window)
    {
        window = false;
        var times = new List<TimeOnly>();
        var day = DateTime.UnixEpoch;
        char part = parts.Length == 1 ? parts[0] : ' ';
        if (FindClock(text, day, part, DateTime.MinValue, HintOf(text)) is { } clock)
        {
            if (step is { } minutes)
            {
                // Jam tunggal pada pengulangan yang rapat, seperti "setiap 2 jam mulai jam 8", belum bisa diikuti.
                if (clock.End is not { } last || (last - clock.Begin).TotalMinutes / minutes > 200) return times;
                for (var t = clock.Begin; t <= last; t = t.AddMinutes(minutes)) times.Add(TimeOnly.FromDateTime(t));
                (text, window) = (Cut(text, clock.Index, clock.Length), true);
                return times;
            }
            for (Clock? next = clock; next is { } c;)
            {
                times.Add(TimeOnly.FromDateTime(c.Begin));
                if (c is { Both: true, End: { } second }) times.Add(TimeOnly.FromDateTime(second));
                text = Cut(text, c.Index, c.Length);
                next = _reminder.Joint.Match(text, c.Index + Trace) is { Success: true } joint ? FindClock(text, day, ' ', DateTime.MinValue, at: joint.Index + joint.Length) : null;
                if (next is { } more) text = text.Remove(c.Index + Trace, more.Index - c.Index - Trace).Insert(c.Index + Trace, new string(' ', more.Index - c.Index - Trace));
            }
        }
        else if (step is null && _reminder.BareHour.Match(text) is { Success: true } bare && int.Parse(bare.Groups["h"].Value) is <= 24 and var h)
        {
            times.Add(TimeOnly.FromDateTime(day.AddMinutes(Resolve(new(h, 0, ' ', part, false), null, null).Begin)));
            text = Cut(text, bare);
        }
        else if (step is null) times.AddRange(parts.Select(c => new TimeOnly(HourOf(c), 0)));
        return [.. times.Distinct().Order()];
    }

    /// <summary>"3 kali sehari": dibagi rata dari pukul 08.00 sampai 20.00.</summary>
    private static List<TimeOnly> Spread(int times) => [.. Enumerable.Range(0, times).Select(i => new TimeOnly(8, 0).AddMinutes(Math.Round(i * 720.0 / (times - 1) / 5) * 5))];
}
