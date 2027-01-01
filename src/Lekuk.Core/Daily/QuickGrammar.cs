using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace Lekuk.Core.Daily;

/// <summary>Aturan baca yang disusun dari kata-kata satu bahasa.</summary>
public sealed partial class QuickGrammar
{
    // Bekas bagian yang sudah dibaca. Kata seperti "pada" atau "sebelum" hanya dibuang bila menempel di sini.
    private const char Mark = '\u0001';
    private const string Start = @"(?<!\w)", End = @"(?!\w)", Never = "(?!)", Dash = "[-–—‑−]";
    // Panjang bekas yang disisipkan Cut.
    private const int Trace = 3;

    private readonly Pieces _words;
    private readonly TaskRules _task;
    private readonly ReminderRules _reminder;
    private readonly MoneyRules _money;
    private readonly bool _monthFirst;
    private readonly Regex _length;

    public string Code { get; }
    public CultureInfo Culture { get; }
    public string StartWord { get; }

    public QuickGrammar(QuickWords w, string code, CultureInfo culture)
    {
        (Code, Culture, StartWord) = (code, culture, w.StartText);
        _monthFirst = culture.DateTimeFormat.ShortDatePattern.StartsWith('M');
        // Regex yang tidak membedakan huruf besar mengikuti budaya saat dibuat, dan huruf i di Turki punya aturannya sendiri.
        var old = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = culture;
        try
        {
            _words = new(w);
            _task = new(_words);
            _reminder = new(_words);
            _money = new(_words, culture);
            _length = New($@"^{_words.Length}$");
        }
        finally { CultureInfo.CurrentCulture = old; }
    }

    private static Regex New(string pattern) => new(pattern, RegexOptions.IgnoreCase);

    /// <summary>Pilihan terpanjang lebih dulu; daftar kosong menjadi pola yang tidak pernah cocok.</summary>
    private static string Any(params IEnumerable<string> words) => words.OrderByDescending(x => x.Length).ToArray() is { Length: > 0 } all ? "(?:" + string.Join('|', all) + ")" : Never;

    /// <summary>Pilihan dalam satu isian, dipisah garis tegak di luar kurung.</summary>
    private static IEnumerable<string> Choices(string alternatives)
    {
        int from = 0, depth = 0;
        for (int i = 0; i < alternatives.Length; i++)
        {
            char c = alternatives[i];
            if (c == '\\') i++;
            else if (c is '(' or '[') depth++;
            else if (c is ')' or ']') depth--;
            else if (c == '|' && depth == 0) { yield return alternatives[from..i]; from = i + 1; }
        }
        yield return alternatives[from..];
    }

    /// <summary>Kata yang masing-masing punya nilai. Yang cocok dikenali dari kelompoknya, jadi polanya boleh melihat kata di sekitarnya.</summary>
    private sealed class Values(string prefix, IEnumerable<KeyValuePair<string, int>> words)
    {
        private readonly (string Word, int Value)[] _all = [.. words.OrderByDescending(w => w.Key.Length).Select(w => (w.Key, w.Value))];

        /// <param name="id">Pembeda bila daftarnya dipakai lebih dari sekali dalam satu pola.</param>
        public string Pattern(string id = "", Func<string, string>? fill = null) => _all.Length == 0 ? Never
            : "(?:" + string.Join('|', _all.Select((w, i) => $"(?<{prefix}{id}_{i}>{fill?.Invoke(w.Word) ?? w.Word})")) + ")";

        public int? Read(Match m, string id = "")
        {
            for (int i = 0; i < _all.Length; i++)
                if (m.Groups[$"{prefix}{id}_{i}"].Success) return _all[i].Value;
            return null;
        }
    }

    /// <summary>Potongan pola yang dipakai bersama.</summary>
    private sealed class Pieces
    {
        public readonly QuickWords W;
        public readonly Values Numbers, Hours, Before, After, Moments;
        public readonly string At, To, And, Range, Link, DayLead, DateLink, Ending, Measure, Units, UnitAfter, AnyPart, Length;
        private readonly Values _minutes, _spans, _monthSpans;

        public Pieces(QuickWords w)
        {
            W = w;
            Numbers = new("nw", w.Numbers);
            Hours = new("hw", w.Hours.Count > 0 ? w.Hours : w.Numbers.Where(n => n.Value <= 12));
            Before = new("qb", [.. w.HalfTo.Select(h => KeyValuePair.Create(h, -30)), .. w.HalfPast.Select(h => KeyValuePair.Create(h, 30)), .. w.BeforeHour]);
            After = new("qa", [.. w.HalfAfter.Select(h => KeyValuePair.Create(h, 30)), .. w.AfterHour]);
            Moments = new("mm", w.Moments);
            _minutes = new("qw", w.Numbers.Where(n => n.Value < 60));
            _spans = new("sp", w.Spans);
            _monthSpans = new("sm", w.MonthSpans);

            (At, To, And) = (Any(w.At), Any(w.To), $"(?:&|{Any(w.And)})");
            Range = $@"\s*(?:{Dash}|{To})\s*";
            Link = $@"(?:{Any(w.PartLink)}\s+)?";
            DayLead = $@"(?:{Any(w.DayLead)}\s+)*";
            DateLink = $@"(?:{Any(w.DateLink)}\s+)?";
            Ending = $"(?:st|nd|rd|th|[ºª°.]|{Any(w.DayEnding)})?";
            Units = Any(w.Minute, w.Hour, w.Day, w.Week, w.Month, w.Year);
            // "28 jam 10": jamnya milik angka sesudahnya.
            UnitAfter = $@"\s*{Units}{End}(?!\s*\d)";
            AnyPart = Any(w.Morning, w.Noon, w.Afternoon, w.Night);
            Measure = $@"\s*(?:%|(?:kgs?|gr?|mg|km|cm|mm|m|ml|cl|lt?|lbs?|oz|x|[kmgt]b|{Any(w.Measure)}){End})";
            Length = $@"(?:{One("")}(?:\s*,?\s*(?:{And}\s+)?{Number("b")}{Unit("b")})?)";
        }

        private static string Any(params string[][] lists) => QuickGrammar.Any(lists.SelectMany(x => x));

        public string Part(string id = "") => $"(?:(?<mo{id}>{Any(W.Morning)})|(?<no{id}>{Any(W.Noon)})|(?<af{id}>{Any(W.Afternoon)})|(?<ni{id}>{Any(W.Night)}))";
        public string Number(string id) => $@"(?:(?<n{id}>\d{{1,3}}(?:[.,]\d{{1,2}})?)\s*|{Numbers.Pattern(id)}\s+)";
        public string Unit(string id) => $"(?:(?<um{id}>{Any(W.Minute)})|(?<uh{id}>{Any(W.Hour)})|(?<ud{id}>{Any(W.Day)})|(?<uw{id}>{Any(W.Week)})|(?<uo{id}>{Any(W.Month)})|(?<uy{id}>{Any(W.Year)}))";
        /// <summary>Jarak yang angkanya tidak ditulis: "sejam", "sebulan".</summary>
        public string Span(string id) => $"(?:{_spans.Pattern(id)}|{_monthSpans.Pattern(id)})";
        private string One(string id) => $"(?:{Number(id)}{Unit(id)}|{Span(id)})";

        /// <summary>Jarak waktu dalam bulan dan menit; "1 jam 30 menit" dijumlahkan.</summary>
        public (int Months, double Minutes) ReadLength(Match m)
        {
            var (a, b) = (Read(m, ""), Read(m, "b"));
            return (a.Months + b.Months, a.Minutes + b.Minutes);
        }

        private (int Months, double Minutes) Read(Match m, string id)
        {
            bool Has(string unit) => m.Groups[unit + id].Success;
            if (_spans.Read(m, id) is { } minutes) return (0, minutes);
            if (_monthSpans.Read(m, id) is { } months) return (months, 0);
            double n = m.Groups["n" + id] is { Success: true } digits ? double.Parse(digits.Value.Replace(',', '.'), CultureInfo.InvariantCulture) : Numbers.Read(m, id) ?? 1;
            return Has("uo") ? ((int)Math.Round(n), 0) : Has("uy") ? ((int)Math.Round(n * 12), 0)
                : (0, n * (Has("uw") ? 10080 : Has("ud") ? 1440 : Has("uh") ? 60 : Has("um") ? 1 : 0));
        }

        /// <summary>Isi {m} dalam tambahan menit: angka atau kata.</summary>
        public Func<string, string> Minutes(string id) => word => word.Replace("{m}", $@"(?:(?<q{id}>\d{{1,2}})|{_minutes.Pattern(id)})");

        /// <summary>Tambahan menit pada jamnya, dari "setengah", "quarter to", atau "lewat 10".</summary>
        public int Shift(Match m, string id) =>
            ((Before.Read(m, id) ?? 0) + (After.Read(m, id) ?? 0)) * (m.Groups["q" + id] is { Success: true } digits ? int.Parse(digits.Value) : _minutes.Read(m, id) ?? 1);
    }

    /// <summary>Lamanya saja: "10 menit", "1 jam 30 menit", atau angka polos yang dibaca sebagai menit.</summary>
    public TimeSpan? Length(string text)
    {
        text = Prepare(text);
        double minutes;
        if (_length.Match(text) is { Success: true } m && _words.ReadLength(m) is { Months: 0 } read) minutes = read.Minutes;
        else if (!double.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out minutes)) return null;
        return minutes is > 0 and <= 1440 ? TimeSpan.FromMinutes(minutes) : null;
    }

    /// <summary>Angka dari aksara lain dibaca sebagai angka biasa; tanda kendali dan tanda arah tulisan dibuang.</summary>
    internal static string Prepare(string text)
    {
        var clean = new StringBuilder(text.Length);
        foreach (char c in text)
        {
            if (c is '\u200E' or '\u200F' or '\u061C' or '\uFEFF' or '\u00AD' or (>= '\u202A' and <= '\u202E') or (>= '\u2066' and <= '\u2069')) continue;
            clean.Append(char.IsControl(c) ? ' ' : c > 127 && char.IsDigit(c) ? (char)('0' + CharUnicodeInfo.GetDecimalDigitValue(c)) : c);
        }
        return clean.ToString().Trim();
    }

    private static string Tidy(string text) => Regex.Replace(text.Replace(Mark, ' '), @"\s{2,}", " ").Trim(' ', ',', '-', '–', '—', ':', ';', '،', '؛');
    private string Capital(string text) => text.Length == 0 ? text : char.ToUpper(text[0], Culture) + text[1..];
    private static string Cut(string text, Match match) => Cut(text, match.Index, match.Length);
    private static string Cut(string text, int index, int length) => text.Remove(index, length).Insert(index, $" {Mark} ");
    private static int Number(Match m, string prefix, int count) => Enumerable.Range(1, count).FirstOrDefault(i => m.Groups[prefix + i].Success);

    // m = pagi, s = siang, a = sore, n = malam
    private static char PartOf(Match m, string id = "") =>
        m.Groups["mo" + id].Success ? 'm' : m.Groups["no" + id].Success ? 's' : m.Groups["af" + id].Success ? 'a' : m.Groups["ni" + id].Success ? 'n' : ' ';
    private static int HourOf(char part) => part switch { 'm' => 8, 's' => 13, 'a' => 16, _ => 19 };
}
