using System.Text.RegularExpressions;

namespace Lekuk.Core.Daily;

public sealed partial class QuickGrammar
{
    private sealed class TaskRules
    {
        public readonly Regex Relative, DayOfNextWeek, Near, Calendar, DayNumber, WeekdayNumber, Weekday, Weekend, NextWeekend, MonthEnd,
            Clock, Moment, Through, Also, ThroughMoment, FirstDay, LastDay, PartAfter, PartBefore, PartWord, HintWord, UnitNext, Lasting, LastingDays, Lead, Tail, Begin, Opening;
        public readonly Values Hints, DayWords, Zones;
        public readonly Regex Both;
        public readonly bool WrittenClock;

        public TaskRules(Pieces p)
        {
            var w = p.W;
            (Hints, DayWords, Zones, WrittenClock) = (new("hi", w.Hints), new("dw", w.DayWords), new("zo", w.Zones), w.WrittenClock);
            Both = New($@"^\s*{p.And}\s*$");
            string after = $@"(?:\s+{p.Link}{p.Part()})?", before = w.PartFirst ? $@"(?:(?<!\d\s*){p.Part()}\s+{p.Link})?" : ""; // "8 malam besok": bagian harinya milik jamnya
            string near = $"(?:(?<today>{Any(w.Today)})|(?<tomorrow>{Any(w.Tomorrow)})|(?<later>{Any(w.AfterTomorrow)})|(?<week>{Any(w.NextWeek)})|(?<month>{Any(w.NextMonth)}))";
            string months = Named("m", w.Months), front = w.MonthFirst ? months : Named("m", w.FrontMonths), dateLead = $@"(?:{Any(w.DateLead)}\s+)?";
            // Singkatan seperti "sun" hanya hari bila didahului "on", atau diikuti jam, tanggal, bagian hari, atau hari lain.
            string anyDay = Any(w.Weekdays.Concat(w.ShortDays).SelectMany(Choices)), join = $@"\s*(?:{Dash}|{p.To}|{p.And})\s*";
            string[] days = w.ShortDays.Length != w.Weekdays.Length ? w.Weekdays : [.. w.Weekdays.Zip(w.ShortDays, (full, brief) =>
                $@"{full}|(?<={Start}{Any(w.DayLead)}\s+|{Start}{anyDay}{join}|{Mark}\s*){Any(Choices(brief))}\.?|{Any(Choices(brief))}\.?(?=[\s,]*(?:{p.At}\s*)?\d|\s+{p.AnyPart}{End}|{join}{anyDay}{End})")];
            string day = $"{p.DayLead}{Named("d", days)}", nextWeek = Any(w.NextWeek.Concat(w.NextDay));

            Relative = New($@"{Start}(?:{Any(w.In)}\s+)?{p.Length}\s+{Any(w.Later)}{End}|{Start}{Any(w.In)}\s+{p.Length}{End}");
            DayOfNextWeek = New($@"{Start}(?:{before}{p.DayLead}{nextWeek}[\s,]+{day}|{before}{day}[\s,]+{p.DateLink}{nextWeek}){after}{End}");
            Near = New($@"{Start}(?:{before}{near}{after}|{Any(w.ThisPart.Select(t => t.Replace("{p}", p.Part())))}|(?<ni>{Any(w.Tonight)})){End}");
            Weekday = New($@"{Start}(?:{before}{p.DayLead}(?:(?<eve>{Any(w.Eve)})\s+)?{Named("d", days)}(?:\s+{Any(w.DayTail)})?{after}){End}");
            Weekend = New($@"{Start}{p.DayLead}{Any(w.Weekend)}{End}");
            NextWeekend = New($@"{Start}{p.DayLead}{Any(w.NextWeekend)}{End}");
            MonthEnd = New($@"{Start}{Any(w.MonthEnd)}{End}");

            string year = $@"(?:,?\s+{p.DateLink}(?<y>\d{{4}}))?", tail = $@"(?:\s*{Any(w.YearTail)}(?!\w))?", size = $"(?!{p.Measure})";
            Calendar = New(string.Join('|',
            [
                $@"{Start}{dateLead}(?:(?<d>\d{{1,2}}){p.Ending}|{DayWords.Pattern()})\s+{p.DateLink}{months}\.?{year}{tail}{End}",
                $@"{Start}{dateLead}{front}\.?\s+(?<d>\d{{1,2}}){p.Ending}{year}(?![\w%/]|[.:]\d){size}",
                $@"(?<![\w/.-])(?<y>\d{{4}})(?<sep>[-/.])(?<b>\d{{1,2}})\k<sep>(?<d>\d{{1,2}})(?![\w/-]|\.\d)",
                $@"(?<![\w/.,-])(?!24/7(?!/))(?<a>\d{{1,2}})/(?<b>\d{{1,2}})(?:/(?<y>\d{{4}}|\d{{2}}))?{tail}(?![\w/]){size}",
                $@"(?<![\w-])(?<a>\d{{1,2}})-(?<b>\d{{1,2}})-(?<y>\d{{4}}){tail}(?![\w-])",
                $@"(?<![\w.,])(?<d>\d{{1,2}})\.(?<b>\d{{1,2}})\.(?<y>\d{{4}}|\d{{2}}){tail}(?!\w|\.\d)",
                w.DotDates ? $@"(?<![\w.,])(?<!{Start}{Any(w.AtClock)}\s+)(?<d>\d{{1,2}})\.(?<b>0?[1-9]|1[0-2])\.?(?!\w|[.,]\d){size}" : Never,
            ]));
            DayNumber = New($@"{Start}(?:{Any(w.DayNumber.Select(t => t.Replace("{d}", @"(?<d>\d{1,2})")))}(?:\s+{p.DateLink}(?<next>{Any(w.NextMonth)}))?|{dateLead}(?<d>\d{{1,2}}){p.Ending}\s+{p.DateLink}(?<next>{Any(w.NextMonth)})){End}");

            // "Senin 28": tanggal, asalkan hari itu memang Senin.
            WeekdayNumber = New($@"{Start}{day}[\s,]+{dateLead}(?<d>\d{{1,2}}){p.Ending}(?![\w%/]|[.,:-]\d|{Dash}\d|\s*(?:{Any(w.Am.Concat(w.Pm))}|{p.AnyPart}){End}|{p.UnitAfter}){size}");

            string separator = w.ClockSeparator.Length > 0 ? Any(w.ClockSeparator) : "[.:]";
            string Half(string i) => $@"\s*(?:(?<am{i}>{Any(w.Am)})|(?<pm{i}>{Any(w.Pm)})){End}";
            // Angka, angka rapat seperti "0930", atau kata; didahului dan diikuti "setengah" atau "lewat 10".
            string Hour(string i, string edge) => $@"(?:{Start}{p.Before.Pattern(i, p.Minutes(i))}\s*|{edge})"
                + $@"(?:(?<h{i}>\d{{1,2}})(?:(?<s{i}>{separator})(?<t{i}>\d{{2}})(?!\d))?|(?<h{i}>\d{{1,2}})(?<t{i}>[0-5]\d)(?<solid{i}>)(?!\d)|{p.Hours.Pattern(i)}{End})"
                + $@"(?:{Half(i)})?(?:\s*(?:(?<mark{i}>{Any(w.ClockMark)})|{Any(w.ClockTail)}){End})?(?:\s+{p.After.Pattern(i, p.Minutes(i))}{End}(?:{Half(i)})?)?(?:\s+{p.Link}{p.Part(i)}{End})?";
            Clock = New($@"(?:{Start}(?<lead>{Any(w.RangeLead)})\s+)?{(w.PartFirst ? $@"(?:{Start}{p.Part("0")}\s+{p.Link})?" : "")}(?:(?<=^|[\s{Mark}])(?<k>{p.At})\s*)?(?:(?<={Mark}[\s,]*)(?<beside>))?"
                + Hour("", @"(?<![\d.,:/-])(?(k)|(?<!\p{L}))")
                + $@"(?:(?<link>{p.Range}){(w.PartFirst ? $@"(?:{p.Part("3")}\s+{p.Link})?" : "")}(?:{p.At}\s*)?{Hour("2", "")})?(?:\s*{Zones.Pattern()}{End})?"
                + $@"(?!\d|[.,:/-]\d|{p.Measure}|\s*{Any(w.Thousand.Concat(w.Million))}{End})");
            Moment = New($@"{Start}(?:{p.At}\s+)?{p.Moments.Pattern()}{End}");

            string through = $@"\G[\s,{Mark}]*(?:{Dash}|{p.To}{End})\s*";
            Through = New(through);
            // "sabtu minggu", "hari ini dan besok": dua hari yang berurutan.
            Also = New($@"\G[\s,]*(?:{p.And}{End})?\s*(?!$)");
            ThroughMoment = New($@"{through}(?:{p.At}\s+)?{p.Moments.Pattern()}{End}");
            FirstDay = New($@"(?:{Start}(?:{Any(w.RangeLead)}\s+)?{dateLead})?(?<![\w.,/:]|\d-)(?<d>\d{{1,2}}){p.Ending}(?:{p.Range}|\s*(?<also>{p.And})\s*)$");
            LastDay = New($@"\G{p.Range}(?<d>\d{{1,2}}){p.Ending}(?![\w%]|[.,:/-]\d|{Half("")}|{p.UnitAfter}){size}");
            PartAfter = New($@"(?<={Mark}[\s,]*){p.Link}{p.Part()}{End}");
            PartBefore = w.PartFirst ? New($@"{Start}{p.Part()}(?=\s+{p.Link}{Mark})") : New(Never);
            PartWord = New($"{Start}{p.Part()}{End}");
            HintWord = New($"{Start}{Hints.Pattern()}{End}");
            UnitNext = New($@"\G\s*{p.Units}{End}");
            string lasting = $@"{Any(w.Lasting)}\s+{p.Length}{End}";
            Lasting = New($@"\G[\s,{Mark}]*{lasting}");
            LastingDays = New($@"(?<={Mark}[\s,)]*){lasting}");

            Lead = New($@"{Start}(?:(?<start>{Any(w.From.Concat(w.Begin))})|{Any(w.By)}|{p.To}|{Any(w.Loose)}|{Any(w.RangeLead)})\s*(?={Mark})");
            Tail = New($@"(?<={Mark}\s*)(?:(?<start>{Any(w.FromAfter)})|{Any(w.ByAfter)}){End}");
            Begin = New($@"^\s*{Any(w.Begin)}{End}");
            Opening = New($@"^[\s,{Mark}]*{Any(w.Opening)}{End}(?=.*\w)");
        }

        private static string Named(string prefix, string[] words) => words.Length == 0 ? Never : "(?:" + string.Join('|', words.Select((x, i) => $"(?<{prefix}{i + 1}>{Any(Choices(x))})")) + ")";
    }

    /// <param name="Dated">Ditulis dengan angka tanggal, jadi bisa menjadi ujung rentang seperti "4-6 Jan".</param>
    /// <param name="Days">Banyaknya hari, untuk akhir pekan.</param>
    private readonly record struct Day(int Index, int Length, DateTime Date, char Part = ' ', bool Dated = false, int Days = 1);
    private readonly record struct Hour(int H, int M, char Half, char Part, bool Exact);
    /// <param name="Both">Dua jam yang disambung "dan", bukan rentang.</param>
    private readonly record struct Clock(DateTime Begin, DateTime? End, int Index, int Length, bool Both = false);

    public bool HasDate(string text, DateTime now) => Prepare(text) is var t && (_task.Relative.IsMatch(t) || FindDay(t, now) is not null);

    /// <summary>Kalimatnya memuat pengulangan yang bisa dipakai tugas.</summary>
    public bool Repeats(string text) => FindRepeat(Prepare(text)) is not null;

    /// <summary>Pengulangan untuk tugas: paling sering sekali sehari.</summary>
    private (Often Every, Repeat Rule)? FindRepeat(string text) =>
        FindOften(text, true) is { } every && every.Times <= 1 && every.Parts.Length <= 1 && RuleOf(every) is { } rule ? (every, rule) : null;

    public QuickTask Task(string text, DateTime now)
    {
        string original = Prepare(text);
        if (FindRepeat(original) is not ({ } every, { } rule)) return Plain(original, original, now);

        var plain = Plain(original, Cut(original, every.Index, every.Length), now, now.Date, every.Parts.Length > 0 ? every.Parts[0] : ' ');
        if (plain.When is not { } when) return plain; // hanya jadwal, tanpa judul
        if (plain is { AllDay: true, Due: null }) plain = plain with { Start = null, Due = when };
        // Yang pertama: hari yang cocok mulai dari tanggal yang ditulis, dan jamnya belum lewat.
        var first = rule.Next(when, plain.AllDay || when.Date > now.Date ? when.Date.AddTicks(-1) : now);
        var shift = first - when;
        return plain with { Start = plain.Start + shift, Due = plain.Due + shift, Repeat = rule.From(first) };
    }

    /// <param name="original">Kalimat utuh, dipakai sebagai judul bila tidak ada sisa selain jadwalnya.</param>
    /// <param name="basis">Hari untuk tugas berulang yang tanggalnya tidak ditulis. Jamnya lalu dibaca seperti pada hari biasa: "setiap senin jam 9" berarti pagi, walau sekarang sudah siang.</param>
    /// <param name="part">Bagian hari yang sudah terbaca di luar <paramref name="rest"/>.</param>
    private QuickTask Plain(string original, string rest, DateTime now, DateTime? basis = null, char part = ' ')
    {
        DateTime? from = null, to = null;
        if (_task.Relative.Match(rest) is { Success: true } relative)
        {
            var (months, minutes) = _words.ReadLength(relative);
            rest = Cut(rest, relative);
            if (months == 0 && minutes % 1440 != 0) return Done(null, now.AddMinutes(minutes) is var at ? at.AddTicks(-(at.Ticks % TimeSpan.TicksPerMinute)) : at, false);
            from = now.Date.AddMonths(months).AddDays(minutes / 1440);
        }
        else if (FindDay(rest, now) is { } day)
        {
            (int begin, int end) = (day.Index, day.Index + day.Length);
            (from, part) = (day.Date, day.Part != ' ' ? day.Part : part);
            if (day.Days > 1) to = day.Date.AddDays(day.Days - 1);
            else if (_task.Through.Match(rest, end) is { Success: true } through && DayAt(rest, through.Index + through.Length, now, day.Date) is { } last) (to, end, part) = (last.Date, last.End, ' ');
            else if (day.Dated && _task.LastDay.Match(rest, end) is { Success: true } second && int.Parse(second.Groups["d"].Value) is var d2 && d2 > day.Date.Day && d2 <= DateTime.DaysInMonth(day.Date.Year, day.Date.Month))
                (to, end) = (day.Date.AddDays(d2 - day.Date.Day), end + second.Length);
            else if (day.Dated && _task.FirstDay.Match(rest[..begin]) is { Success: true } first && int.Parse(first.Groups["d"].Value) is var d1 && d1 > 0 && d1 < day.Date.Day
                && (!first.Groups["also"].Success || d1 == day.Date.Day - 1))
                (from, to, begin) = (day.Date.AddDays(d1 - day.Date.Day), day.Date, first.Index);
            else if (part == ' ' && _task.Also.Match(rest, end) is { Success: true } also && DayAt(rest, also.Index + also.Length, now, day.Date) is { } next && next.Date == day.Date.AddDays(1)) (to, end) = (next.Date, next.End);
            rest = Cut(rest, begin, end - begin);
            // "Kamis, 31 Desember" dan "besok (25/12)": penyebutan kedua untuk hari yang sama ikut dibuang.
            foreach (Match again in _task.Weekday.Matches(rest).Concat(_task.Calendar.Matches(rest)))
            {
                if (!Beside(rest, again) || (Number(again, "d", 7) is > 0 and var n ? n % 7 != (int)from.Value.DayOfWeek : ReadDate(again, now) != from)) continue;
                if (part == ' ' && to is null) part = PartOf(again);
                rest = Cut(rest, again);
                break;
            }
        }
        from ??= basis;
        if (from is not null && to is null && part == ' ' && (_task.PartAfter.Match(rest) is { Success: true } beside || (beside = _task.PartBefore.Match(rest)).Success))
            (part, rest) = (PartOf(beside), Cut(rest, beside));

        if (FindClock(rest, from, part, basis is null ? now : DateTime.MinValue, HintOf(original)) is { } clock)
        {
            rest = Cut(rest, clock.Index, clock.Length);
            var end = clock.End ?? ReadEnd(ref rest, clock.Index + Trace, clock.Begin, now);
            if (to is { } last) end = last + (end ?? clock.Begin).TimeOfDay;
            string title = Clean(rest, out bool starts);
            return end is not null ? Done(clock.Begin, end, false, title) : starts ? Done(clock.Begin, null, false, title) : Done(null, clock.Begin, false, title);
        }
        if (from is null) return Done(null, null, false, _task.Opening.Replace(original, "").Trim());
        if (to is null && _task.LastingDays.Match(rest) is { Success: true } lasting && _words.ReadLength(lasting) is (0, >= 1440 and var days) && days % 1440 == 0)
            (to, rest) = (from.Value.AddDays(days / 1440 - 1), Cut(rest, lasting));
        if (part != ' ' && to is null) return Done(null, from.Value.AddHours(HourOf(part)), false);
        string name = Clean(rest, out bool begins);
        return to is not null ? Done(from, to, true, name) : begins ? Done(from, null, true, name) : Done(null, from, true, name);

        QuickTask Done(DateTime? start, DateTime? due, bool allDay, string? title = null) =>
            (title ?? Clean(rest, out _)) is { Length: > 0 } name ? new(Capital(name), start, due, allDay) : new(Capital(original));
    }

    private Day? FindDay(string text, DateTime now)
    {
        // Pekan depan dihitung mulai hari Senin.
        var monday = now.Date.AddDays(-(((int)now.DayOfWeek + 6) % 7));
        // Akhir pekan di negara Arab umumnya Jumat dan Sabtu.
        var weekend = monday.AddDays(Code == "ar" ? 4 : 5);
        if (_task.DayOfNextWeek.Match(text) is { Success: true } next) return new(next.Index, next.Length, monday.AddDays(6 + Number(next, "d", 7)), PartOf(next));
        foreach (Match m in _task.DayNumber.Matches(text))
            if (m.Groups["next"].Success && ReadDate(m, now) is { } later) return new(m.Index, m.Length, later, Dated: true);
        if (_task.NextWeekend.Match(text) is { Success: true } far) return new(far.Index, far.Length, weekend.AddDays(7), Days: 2);
        if (_task.Near.Match(text) is { Success: true } near)
        {
            bool Has(string name) => near.Groups[name].Success;
            return new(near.Index, near.Length, Has("tomorrow") ? now.Date.AddDays(1) : Has("later") ? now.Date.AddDays(2) : Has("week") ? now.Date.AddDays(7) : Has("month") ? now.Date.AddMonths(1) : now.Date, PartOf(near));
        }
        foreach (Match m in _task.Calendar.Matches(text).Concat(_task.DayNumber.Matches(text)))
            if (ReadDate(m, now) is { } date) return new(m.Index, m.Length, date, Dated: true);
        foreach (Match m in _task.WeekdayNumber.Matches(text))
            if (ReadDate(m, now) is { } date && (int)date.DayOfWeek == Number(m, "d", 7) % 7 && (date.Day > 12 || Follows(m))) return new(m.Index, m.Length, date, Dated: true);
        if (_task.MonthEnd.Match(text) is { Success: true } end) return new(end.Index, end.Length, new DateTime(now.Year, now.Month, DateTime.DaysInMonth(now.Year, now.Month)));
        if (_task.Weekend.Match(text) is { Success: true } free) return now.Date > weekend ? new(free.Index, free.Length, now.Date) : new(free.Index, free.Length, weekend, Days: 2);
        if (_task.Weekday.Match(text) is not { Success: true } weekday) return null;
        int ahead = (Number(weekday, "d", 7) % 7 - (int)now.DayOfWeek + 7) % 7;
        if (weekday.Groups["eve"].Success) return new(weekday.Index, weekday.Length, now.Date.AddDays((ahead + 6) % 7), 'n');
        return new(weekday.Index, weekday.Length, now.Date.AddDays(ahead == 0 ? 7 : ahead), PartOf(weekday));

        // "Senin 4" bisa berarti pukul 4, kecuali disambung hari lain: "Senin 11 sampai Jumat 15".
        bool Follows(Match m) => _task.Through.Match(text, m.Index + m.Length) is { Success: true } to && _task.WeekdayNumber.Match(text, to.Index + to.Length) is { Success: true } second && second.Index == to.Index + to.Length;
    }

    /// <summary>Hari yang ditulis tepat di tempat ini, untuk ujung sebuah rentang.</summary>
    /// <param name="after">Hari pertamanya; ujungnya harus sesudah itu.</param>
    private (DateTime Date, int End)? DayAt(string text, int index, DateTime now, DateTime after)
    {
        // Bekas di depannya menandai bahwa di sini memang diharapkan sebuah hari, jadi singkatannya boleh dibaca.
        string tail = Mark + text[index..];
        foreach (var today in new[] { now, after })
        {
            if (FindDay(tail, today) is not { } day) return null;
            // "Rabu 7 Jan": nama harinya mendahului tanggalnya.
            string lead = tail[1..day.Index].Trim(' ', ',');
            if (lead.Length > 0 && !(_task.Weekday.Match(lead) is { Success: true, Index: 0 } name && name.Length == lead.Length)) return null;
            if (day.Date > after && day.Date < after.AddYears(1)) return (day.Date, index - 1 + day.Index + day.Length);
        }
        return null;
    }

    private Clock? FindClock(string text, DateTime? date, char part, DateTime now, int? hint = null, int? at = null)
    {
        foreach (Match m in at is { } place ? (IEnumerable<Match>)[_task.Clock.Match(text, place)] : _task.Clock.Matches(text))
        {
            if (!m.Success || (at is not null && m.Index != at)) break;
            bool Has(string name) => m.Groups[name].Success;
            if (ReadHour(m, "", "0") is not { } first) continue;
            // "9.00 - 7 jan": yang kedua tanggal, bukan jam.
            var second = Has("link") && !IsDate(m.Groups["link"].Index + m.Groups["link"].Length) ? ReadHour(m, "2", "3") : null;
            bool ranged = second is not null, digits = Has("h"), solid = Has("solid");
            bool written = Has("s") && (m.Groups["s"].Value != "." || m.Groups["h"].Length == 2);
            bool sure = at is not null || Has("k") || Has("mark") || Has("mark2") || first.Half != ' ' || second is { Half: not ' ' } || (Has("lead") && ranged) || _words.Before.Read(m) is not null
                || (digits && (first.Part != ' ' || second is { Part: not ' ' }))
                || (digits && !solid && (written || (_words.After.Read(m) is not null && !Has("q"))))
                || (digits && !solid && Has("beside") && (ranged || Has("t")) && !_task.UnitNext.IsMatch(text, m.Index + m.Length));
            if (!sure) continue; // "beli 2 buku" bukan jam

            var (begin, length, guess) = Resolve(first.Part == ' ' ? first with { Part = part } : first, second, hint);
            var day = date ?? now.Date;
            // "Besok malam jam 1" sudah lewat tengah malam; "besok jam 1 malam" tetap besok.
            var start = day.AddMinutes(begin + (part == 'n' && first.Part == ' ' && begin < 300 ? 1440 : 0));
            var end = length is { } minutes ? start.AddMinutes(minutes) : (DateTime?)null;
            if (start <= now && day == now.Date)
            {
                // Jam yang sudah lewat hari ini berarti malamnya, atau besok bila harinya tidak disebut.
                if (guess && start.Hour is > 0 and < 12 && start.AddHours(12) > now && !(end?.AddHours(12) > day.AddDays(1))) (start, end) = (start.AddHours(12), end?.AddHours(12));
                else if (date is null || (start.Hour < 5 && first.Part == 'n')) (start, end) = (start.AddDays(1), end?.AddDays(1));
            }
            if (_task.Zones.Read(m) is { } zone)
            {
                var shift = TimeZoneInfo.Local.GetUtcOffset(start) - TimeSpan.FromHours(zone);
                (start, end) = (start + shift, end + shift);
            }
            // Kata seperti "de" atau "from" hanya bagian dari jamnya bila yang ditulis rentang.
            int from = Has("lead") && !ranged ? m.Groups["lead"].Index + m.Groups["lead"].Length : m.Index;
            int to = Has("link") && !ranged ? m.Groups["link"].Index : m.Index + m.Length;
            return new(start, end, from, to - from, ranged && _task.Both.IsMatch(m.Groups["link"].Value));
        }
        if (at is null && _task.Moment.Match(text) is { Success: true } moment)
        {
            var when = (date ?? now.Date).AddMinutes(MomentOf(moment));
            return new(date is null && when <= now ? when.AddDays(1) : when, null, moment.Index, moment.Length);
        }
        return null;

        bool IsDate(int index) => _task.Calendar.Match(text, index) is { Success: true } m && m.Index == index && ReadDate(m, now) is not null;
    }

    private int MomentOf(Match m) => _words.Moments.Read(m) is { } value ? value < 100 ? value * 60 : value / 100 * 60 + value % 100 : 0;

    private Hour? ReadHour(Match m, string id, string lead)
    {
        var (h, t) = (m.Groups["h" + id], m.Groups["t" + id]);
        int? hour = h.Success ? int.Parse(h.Value) : _words.Hours.Read(m, id);
        int minute = t.Success ? int.Parse(t.Value) : 0;
        if (hour is null or > 24 || minute > 59) return null;
        char part = PartOf(m, id);
        return new(hour.Value, minute + _words.Shift(m, id), m.Groups["am" + id].Success ? 'a' : m.Groups["pm" + id].Success ? 'p' : ' ',
            part != ' ' ? part : PartOf(m, lead), t.Success && (h.Length == 2 || _task.WrittenClock));
    }

    /// <summary>Menit sejak tengah malam, panjang rentangnya, dan apakah pagi atau sorenya hanya dugaan.</summary>
    private static (int Begin, int? Length, bool Guess) Resolve(Hour a, Hour? b, int? hint)
    {
        bool guess = a.Half == ' ' && a.Part == ' ' && !a.Exact && a.H is > 0 and <= 12;
        int[] begins = Options(a);
        if (b is not { } to) return (Pick(begins), null, guess && hint is null);
        bool known = to.Half != ' ' || to.Part != ' ' || to.H > 12;
        if (!guess || !known) begins = [Pick(begins)];
        int[] ends = known ? Options(to) : a.H > 12 ? [to.H * 60 + to.M] : Options(to with { Exact = false });
        // "9 sampai 5" dan "7 sampai 9 malam": rentang terpendek yang mungkin.
        var best = begins.SelectMany(x => ends, (x, y) => (Begin: x, Length: ((y - x) % 1440 + 1440) % 1440 is > 0 and var span ? span : 1440)).MinBy(r => r.Length);
        return (best.Begin, best.Length, guess && !known && hint is null);

        static int[] Options(Hour x) =>
        [
            .. (x.Half != ' ' ? [x.H % 12 + (x.Half == 'p' ? 12 : 0)]
                : x.Part != ' ' ? [InPart(x.H, x.Part)]
                : x.Exact || x.H is 0 or > 12 ? [x.H] : (int[])[x.H, x.H + 12]).Select(h => h * 60 + x.M),
        ];

        // Tanpa petunjuk, "jam 3" hampir selalu berarti sore.
        int Pick(int[] options) => options.Length == 1 ? options[0]
            : hint is { } h ? options.MinBy(o => Math.Min(Math.Abs(o - h * 60), 1440 - Math.Abs(o - h * 60))) : options[a.H <= 5 ? 1 : 0];

        static int InPart(int h, char part) => part switch
        {
            'n' => h == 12 ? 24 : h is >= 5 and < 12 ? h + 12 : h,
            's' => h is >= 1 and <= 4 ? h + 12 : h,
            'a' => h < 12 ? h + 12 : h,
            _ => h,
        };
    }

    /// <summary>Jam kira-kira dari kata di judulnya, misalnya "makan malam" atau "lunch".</summary>
    private int? HintOf(string text)
    {
        var hints = _task.HintWord.Matches(text).Select(m => _task.Hints.Read(m)!.Value).Distinct().ToList();
        if (hints.Count == 0) hints = [.. _task.PartWord.Matches(text).Select(m => PartOf(m) switch { 'm' => 9, 's' => 13, 'a' => 16, _ => 22 }).Distinct()];
        return hints.Count == 1 ? hints[0] : null;
    }

    /// <summary>Waktu selesai yang ditulis terpisah: "sampai tengah malam", "sampai minggu jam 8", atau "selama 2 jam".</summary>
    private DateTime? ReadEnd(ref string text, int index, DateTime begin, DateTime now)
    {
        if (_task.ThroughMoment.Match(text, index) is { Success: true } moment)
        {
            text = Cut(text, moment);
            return begin.Date.AddMinutes(MomentOf(moment)) is var end && end > begin ? end : end.AddDays(1);
        }
        if (_task.Lasting.Match(text, index) is { Success: true } lasting)
        {
            var (months, minutes) = _words.ReadLength(lasting);
            text = Cut(text, lasting);
            return begin.AddMonths(months).AddMinutes(minutes);
        }
        if (_task.Through.Match(text, index) is not { Success: true } through) return null;
        int from = through.Index + through.Length;
        if (DayAt(text, from, now, begin.Date) is { } day)
        {
            int next = day.End + text[day.End..].TakeWhile(c => c is ' ' or ',').Count();
            var time = FindClock(text, day.Date, ' ', now, at: next);
            text = Cut(text, index, (time is { } t ? t.Index + t.Length : day.End) - index);
            return time?.Begin ?? day.Date + begin.TimeOfDay;
        }
        if (FindClock(text, begin.Date, ' ', begin, at: from) is not { } clock) return null;
        int after = clock.Index + clock.Length;
        var late = DayAt(text, after, now, begin.Date);
        text = Cut(text, index, (late?.End ?? after) - index);
        return late is { } l ? l.Date + clock.Begin.TimeOfDay : clock.Begin > begin ? clock.Begin : clock.Begin.AddDays(1);
    }

    /// <summary>Membuang kata yang menempel pada waktu yang sudah dibaca, lalu merapikan sisanya.</summary>
    private string Clean(string text, out bool starts)
    {
        text = _task.Opening.Replace(text, "");
        bool found = _task.Begin.IsMatch(text);
        if (found) text = _task.Begin.Replace(text, "");
        for (string before = ""; before != text;)
        {
            before = text;
            text = EmptyBrackets.Replace(_task.Tail.Replace(_task.Lead.Replace(text, Note), Note), $" {Mark} ");
        }
        starts = found;
        return Tidy(BeforeComma.Replace(FinalStop.Replace(text, ""), ""));

        string Note(Match m)
        {
            found |= m.Groups["start"].Success;
            return "";
        }
    }

    [GeneratedRegex(@"[(\[]\s*\u0001[\s,\u0001]*[)\]]")] private static partial Regex EmptyBrackets { get; }
    [GeneratedRegex(@"(?<=\u0001[\s,\u0001]*)[.!…]+\s*$")] private static partial Regex FinalStop { get; }
    [GeneratedRegex(@"\s*\u0001[\s\u0001]*(?=[,;.!?])")] private static partial Regex BeforeComma { get; }
    [GeneratedRegex(@"^[\s,()]*\u0001")] private static partial Regex MarkAhead { get; }
    [GeneratedRegex(@"\u0001[\s,()]*$")] private static partial Regex MarkBehind { get; }

    private static bool Beside(string text, Match m) => MarkAhead.IsMatch(text[(m.Index + m.Length)..]) || MarkBehind.IsMatch(text[..m.Index]);

    private DateTime? ReadDate(Match match, DateTime now)
    {
        bool Has(string name) => match.Groups[name].Success;
        int Read(string name) => int.Parse(match.Groups[name].Value);
        bool named = Number(match, "m", 12) is > 0, dated = Has("y"), monthly = false;
        int day = Has("d") ? Read("d") : _task.DayWords.Read(match) ?? 0, month;
        if (named) month = Number(match, "m", 12);
        else if (Has("a"))
        {
            // Urutannya mengikuti kebiasaan bahasanya, kecuali bila hanya satu yang mungkin.
            (day, month) = _monthFirst ? (Read("b"), Read("a")) : (Read("a"), Read("b"));
            if (month > 12 && day <= 12) (day, month) = (month, day);
        }
        else if (Has("b")) month = Read("b");
        else (month, monthly) = (Has("next") ? now.AddMonths(1).Month : now.Month, !Has("next"));
        if (month is < 1 or > 12 || day is < 1 or > 31) return null;
        if (dated) return Read("y") is var y && (y < 100 ? 2000 + y : y) is >= 1 and <= 9998 and var year && day <= DateTime.DaysInMonth(year, month) ? new DateTime(year, month, day) : null;
        // Tanpa tahun atau bulan: yang terdekat mulai hari ini, dan hanya bulan yang memang punya tanggal itu.
        var first = new DateTime(now.Year, month, 1);
        for (int i = 0; i < 9; i++, first = monthly ? first.AddMonths(1) : first.AddYears(1))
            if (day <= DateTime.DaysInMonth(first.Year, first.Month) && first.AddDays(day - 1) >= now.Date) return first.AddDays(day - 1);
        return null;
    }
}
