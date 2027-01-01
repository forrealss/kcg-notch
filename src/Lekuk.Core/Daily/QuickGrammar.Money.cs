using System.Globalization;
using System.Text.RegularExpressions;

namespace Lekuk.Core.Daily;

public sealed partial class QuickGrammar
{
    private sealed class MoneyRules
    {
        public readonly Regex Amount, Income, Link, Each, Measured;
        public readonly Values Sums;
        public readonly (string Name, Regex Words)[] Categories;

        public MoneyRules(Pieces p, CultureInfo culture)
        {
            var w = p.W;
            Sums = new("su", w.Sums);
            // Rusia dan Polandia memisahkan ribuan dengan spasi; di bahasa lain hanya bila mata uangnya ditulis.
            bool spaced = char.IsWhiteSpace(culture.NumberFormat.NumberGroupSeparator.FirstOrDefault());
            string currency = $@"(?:\p{{Sc}}|r\$|rm|zł|tl|rp\.?|{Any(w.Currency)})", scale = $@"(?:(?<x3>{Any(w.Thousand)})|(?<x6>{Any(w.Million)})|(?<x9>{Any(w.Billion)}))";
            string number = string.Join('|',
            [
                $@"(?<whole>(?!0)\d{{1,3}}(?<sep>[.,'’\u00A0\u202F{(spaced ? " " : "")}])\d{{3}}(?:\k<sep>\d{{3}})*)(?:(?!\k<sep>)[.,](?<part>\d{{1,3}}))?(?!\d)",
                $@"(?<whole>\d{{1,3}}(?: \d{{3}})+)(?:[.,](?<part>\d{{1,2}}))?(?=\s*{currency})",
                @"(?<whole>\d{1,2}(?:,\d{2})+,\d{3})(?:\.(?<part>\d{1,2}))?(?!\d)", // India: 1,50,000
                @"(?<whole>0)[.,](?<part>\d{1,3})(?!\d)",
                @"(?<whole>\d+)(?:[.,'’´](?<part>\d{1,2}))?(?!\d)",
            ]);
            string cents = $@"\s*(?:{p.And}\s+)?(?<cents>\d{{1,2}})\s*{Any(w.Cents)}{End}";
            Amount = New($@"(?<![\w.,/:])(?:(?<times>\d{{1,2}})\s*[x×*]\s*)?(?<sign>[+\-−])?\s*(?:(?<cur>{currency})\s*)?(?:(?:{number})(?!\s*%|[/:]\d)|{Sums.Pattern()}{End}|{p.Numbers.Pattern()}(?=\s+(?:{scale}|{currency}){End}))"
                + $@"(?:\s*{scale})?(?:\s*(?<hundredth>{Any(w.Cents)})|\s*(?<cur>{currency})(?:{cents}|\s+(?<cents>\d{{2}})(?!\d|[.,]\d|{p.Measure}|\s*{currency}))?)?{End}");
            Measured = New($@"\G{p.Measure}");
            Income = New($"{Start}{Any(w.Income)}{End}");
            Link = New($@"{Start}{Any(w.MoneyLink)}\s*(?={Mark})|(?<={Mark}\s*){Any(w.MoneyLink)}{End}");
            Each = New($@"(?<![\w.,/:])(?<count>\d{{1,3}})(?![\d.,/:])(?<item>.*?)(?<!\w){Any(w.Each)}\s*(?={Mark})");
            Categories = [.. w.Categories.Select(c => (c.Key, New($"{Start}{Any(c.Value)}{End}")))];
        }
    }

    [GeneratedRegex(@"(?<=^|\s)#([\p{L}\p{N}_-]+)")] private static partial Regex Tag { get; }

    public QuickMoney? Money(string text, int decimals = 2)
    {
        text = Prepare(text).Replace('٫', '.').Replace('٬', ',');
        var amounts = _money.Amount.Matches(text).Select(m => (Match: m, Value: Value(m))).Where(x => x.Value > 0).ToList();
        // "2 kopi 50rb": angka dengan satuan uang lebih meyakinkan daripada jumlah barang, lalu angka dengan pecahan: "99 speedmart 35.80".
        var (match, value) = amounts.Where(x => new[] { "x3", "x6", "x9", "cur", "sign", "hundredth" }.Any(g => x.Match.Groups[g].Success)).Concat(amounts.Where(x => x.Match.Groups["part"].Length == 2))
            .Concat(amounts.Where(x => !Measured(x.Match)).OrderByDescending(x => x.Value)).FirstOrDefault();
        if (match is null) return null;

        string rest = Cut(text, match), category = "";
        if (_money.Each.Match(rest) is { Success: true } each)
        {
            value *= int.Parse(each.Groups["count"].Value);
            int end = each.Groups["item"].Index + each.Groups["item"].Length;
            rest = Cut(rest, end, each.Index + each.Length - end);
        }
        if (Tag.Match(rest) is { Success: true } tag)
        {
            category = Capital(tag.Groups[1].Value);
            rest = Cut(rest, tag);
        }
        string words = rest;
        if (category.Length == 0) category = _money.Categories.FirstOrDefault(c => c.Words.IsMatch(words)).Name ?? "Lainnya";
        string sign = match.Groups["sign"].Value, note = Capital(Tidy(_money.Link.Replace(rest, "")));
        bool income = sign == "+" || (sign.Length == 0 && _money.Income.IsMatch(rest));
        return value is > 0 and <= 1_000_000_000_000 ? new(income ? value : -value, category, note) : null;

        bool Measured(Match m) => _money.Measured.IsMatch(text, m.Index + m.Length);

        decimal Value(Match m)
        {
            var (whole, part) = (m.Groups["whole"].Value, m.Groups["part"].Value);
            // Dinar dan rial di beberapa negara punya tiga angka di belakang koma.
            if (decimals == 3 && part.Length == 0 && m.Groups["sep"] is { Success: true, Value: "." or "," } && whole.Length is var n && whole.Count(c => !char.IsAsciiDigit(c)) == 1) (whole, part) = (whole[..(n - 4)], whole[(n - 3)..]);
            decimal value = whole.Length == 0 ? _money.Sums.Read(m) ?? _words.Numbers.Read(m) ?? 0
                : decimal.TryParse($"{string.Concat(whole.Where(char.IsAsciiDigit))}.{part}0", NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out decimal typed) ? typed : 0;
            value *= m.Groups["x3"].Success ? 1_000 : m.Groups["x6"].Success ? 1_000_000 : m.Groups["x9"].Success ? 1_000_000_000 : 1;
            if (m.Groups["hundredth"].Success) value /= 100;
            if (m.Groups["cents"] is { Success: true } cents) value += int.Parse(cents.Value) / 100m;
            if (m.Groups["times"] is { Success: true } times) value *= int.Parse(times.Value); // "2 x 15rb"
            return value <= 1_000_000_000_000 ? value : 0;
        }
    }
}
