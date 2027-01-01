using System.Globalization;
using System.Text.RegularExpressions;
using Lekuk.Core.Daily;

namespace Lekuk.Core.Search;

/// <summary>Hitungan singkat di kotak cari, misalnya "12.500 x 4" atau "15% dari 80rb".</summary>
public static partial class Calculator
{
    /// <param name="Of">"dari" pada "15% dari 80".</param>
    /// <param name="Scale">"rb" dan "jt" dalam bahasa tampilan.</param>
    private sealed record Words(string Code, Regex Of, Regex Scale);
    private static Words? _words;

    private static Words Read()
    {
        if (_words is { } ready && ready.Code == Current.Code) return ready;
        var w = QuickWords.For(Current.Code);
        return _words = new(Current.Code, new($@"\G(?:{Any(w.Of)})(?!\w)", RegexOptions.IgnoreCase), new($@"\G(?:(?<x3>{Any(w.Thousand)})|(?<x6>{Any(w.Million)})|(?<x9>{Any(w.Billion)}))(?!\w)", RegexOptions.IgnoreCase));

        static string Any(string[] words) => words.Length == 0 ? "(?!)" : string.Join('|', words.OrderByDescending(x => x.Length));
    }

    /// <returns>Null bila teksnya bukan hitungan.</returns>
    public static decimal? Evaluate(string text, CultureInfo culture)
    {
        if (text.Length > 200) return null; // juga membatasi kedalaman kurung
        if (Open(text, culture) is not { } parser) return null;
        try
        {
            decimal value = parser.Sum();
            return parser is { AtEnd: true, HasOperator: true } ? value : null;
        }
        catch (Exception ex) when (ex is FormatException or OverflowException or DivideByZeroException) { return null; }
    }

    /// <summary>Satu angka saja, misalnya "50rb" atau "1.250,5".</summary>
    public static decimal? Number(string text, CultureInfo culture)
    {
        if (Open(text, culture) is not { } parser) return null;
        try { return parser.Number() is var value && parser.AtEnd ? value : null; }
        catch (Exception ex) when (ex is FormatException or OverflowException) { return null; }
    }

    private static Parser? Open(string text, CultureInfo culture)
    {
        text = QuickGrammar.Prepare(text).Replace('٫', '.').Replace('٬', ',').Replace('٪', '%');
        return text.Any(char.IsAsciiDigit) ? new(culture.TextInfo.ToLower(text), culture.NumberFormat.NumberDecimalSeparator == ",", Read()) : null;
    }

    public static string Format(decimal value, CultureInfo culture) => Math.Round(value, 8).ToString("#,0.########", culture);

    [GeneratedRegex(@"\G\d{1,3}(?:[ \u00A0\u202F]\d{3})+(?!\d)(?:[.,]\d+)?|\G[\d.,]+")] private static partial Regex Digits { get; }

    private sealed class Parser(string text, bool commaIsDecimal, Words words)
    {
        private int _at;
        private bool _percent; // nilai yang baru dibaca adalah persentase murni

        public bool HasOperator { get; private set; }
        public bool AtEnd { get { Skip(); return _at == text.Length; } }

        public decimal Sum()
        {
            decimal left = Product();
            while (true)
            {
                int sign = Take("+") ? 1 : Take("-") || Take("−") ? -1 : 0;
                if (sign == 0) break;
                HasOperator = true;
                decimal right = Product();
                // "200rb - 10%" berarti dikurangi sepuluh persen dari 200rb.
                left += sign * (_percent ? left * right : right);
                _percent = false;
            }
            return left;
        }

        private decimal Product()
        {
            decimal left = Power();
            while (true)
            {
                if (Take("*") || Take("×") || Take("x") || Take(words.Of) is not null) left *= Power();
                else if (Take("/") || Take("÷") || Take(":")) left /= Power();
                else break;
                HasOperator = true;
                _percent = false;
            }
            return left;
        }

        private decimal Power()
        {
            if (Take("-") || Take("−")) return -Power();
            decimal value = Atom();
            if (!Take("^")) return value;
            HasOperator = true;
            decimal exponent = Power();
            _percent = false;
            return checked((decimal)Math.Pow((double)value, (double)exponent));
        }

        private decimal Atom()
        {
            _percent = false;
            decimal value;
            if (Take("("))
            {
                value = Sum();
                if (!Take(")")) throw new FormatException();
                _percent = false;
            }
            else if (Take("%")) return Percent(Number()); // "%15" di Turki
            else value = Number();
            if (Take("%")) value = Percent(value);
            return value;

            decimal Percent(decimal number)
            {
                HasOperator = _percent = true;
                return number / 100;
            }
        }

        public decimal Number()
        {
            string raw = Take(Digits)?.Value ?? "";
            if (!raw.Any(char.IsAsciiDigit)) throw new FormatException();
            decimal value = decimal.Parse(raw.Any(char.IsWhiteSpace) ? string.Concat(raw.Where(c => !char.IsWhiteSpace(c))).Replace(',', '.') : Plain(raw), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture);
            return Take(words.Scale) is not { } scale ? value : value * (scale.Groups["x3"].Success ? 1_000 : scale.Groups["x6"].Success ? 1_000_000 : 1_000_000_000);
        }

        // "1.500" bisa berarti seribu lima ratus atau satu setengah; ikuti kebiasaan bahasa pengguna.
        private string Plain(string raw)
        {
            int dot = raw.LastIndexOf('.'), comma = raw.LastIndexOf(',');
            char mark = dot >= 0 && comma >= 0 ? (dot > comma ? '.' : ',') : dot >= 0 ? '.' : ',';
            int last = raw.LastIndexOf(mark);
            bool grouping = last >= 0 && (raw.Count(c => c == mark) > 1 || (raw.Length - last - 1 == 3 && mark == (commaIsDecimal ? '.' : ',') && last is > 0 and <= 3));
            string digits = raw.Replace(mark == '.' ? "," : ".", "");
            return grouping ? digits.Replace(mark.ToString(), "") : digits.Replace(mark, '.');
        }

        private Match? Take(Regex pattern)
        {
            Skip();
            if (pattern.Match(text, _at) is not { Success: true } match) return null;
            _at += match.Length;
            return match;
        }

        private bool Take(string symbol)
        {
            Skip();
            if (!text.AsSpan(_at).StartsWith(symbol)) return false;
            _at += symbol.Length;
            return true;
        }

        private void Skip() { while (_at < text.Length && text[_at] == ' ') _at++; }
    }
}
