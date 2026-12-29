using System.Globalization;
using System.Text;

namespace Lekuk.Core.Daily;

/// <param name="Amount">Pengeluaran bernilai negatif.</param>
public sealed record MoneyEntry(long Id, DateTime At, decimal Amount, string Category, string Note);

public sealed record MoneyMonth(decimal In, decimal Out, IReadOnlyList<(string Category, decimal Amount)> Spending, IReadOnlyList<MoneyEntry> Entries)
{
    public decimal Balance => In - Out;
}

public sealed class MoneyBook(Store store)
{
    public long Add(QuickMoney m, DateTime at) =>
        store.Insert("INSERT INTO money(at, cents, mills, category, note) VALUES($at, $cents, $mills, $category, $note)",
            ("$at", at), ("$cents", Thousandths(m.Amount) / 10), ("$mills", Thousandths(m.Amount) % 10), ("$category", m.Category), ("$note", m.Note));

    private static long Thousandths(decimal amount) => (long)Math.Round(amount * 1000);

    public void Delete(long id) => store.Run("DELETE FROM money WHERE id=$id", ("$id", id));

    public void Restore(MoneyEntry e) => store.Run("INSERT OR IGNORE INTO money(id, at, cents, mills, category, note) VALUES($id, $at, $cents, $mills, $category, $note)",
        ("$id", e.Id), ("$at", e.At), ("$cents", Thousandths(e.Amount) / 10), ("$mills", Thousandths(e.Amount) % 10), ("$category", e.Category), ("$note", e.Note));

    public MoneyMonth Month(DateTime month)
    {
        var from = new DateTime(month.Year, month.Month, 1);
        var entries = Read("WHERE at >= $from AND at < $to ORDER BY at DESC, id DESC", ("$from", from), ("$to", from.AddMonths(1)));
        var spending = entries.Where(e => e.Amount < 0).GroupBy(e => e.Category).Select(g => (g.Key, -g.Sum(e => e.Amount))).OrderByDescending(x => x.Item2).ToList();
        return new(entries.Where(e => e.Amount > 0).Sum(e => e.Amount), spending.Sum(x => x.Item2), spending, entries);
    }

    /// <summary>CSV yang aman dibuka di Excel; teks yang tampak seperti rumus dinetralkan.</summary>
    public string Csv()
    {
        var text = new StringBuilder(string.Join(',', new[] { T("Tanggal"), T("Kategori"), T("Catatan"), T("Jumlah") }.Select(Cell))).Append("\r\n");
        foreach (var e in Read("ORDER BY at, id"))
            text.Append(e.At.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture)).Append(',').Append(Cell(e.Category)).Append(',').Append(Cell(e.Note))
                .Append(',').Append(e.Amount.ToString("0.###", CultureInfo.InvariantCulture)).Append("\r\n");
        return text.ToString();

        static string Cell(string value)
        {
            if (value.Length > 0 && "=+-@\t".Contains(value[0])) value = "'" + value;
            return $"\"{value.Replace("\"", "\"\"")}\"";
        }
    }

    private List<MoneyEntry> Read(string where, params (string, object?)[] values) =>
        store.Read($"SELECT id, at, cents * 10 + mills, category, note FROM money {where}", r => new MoneyEntry(r.GetInt64(0), Store.Time(r, 1), r.GetInt64(2) / 1000m, r.GetString(3), r.GetString(4)), values);

    // Dinar di Kuwait, Bahrain, Yordania, Libya, dan Tunisia serta rial di Oman dibagi seribu, bukan seratus.
    private static readonly HashSet<string> InThousandths = new(StringComparer.OrdinalIgnoreCase) { "KWD", "KD", "BHD", "BD", "JOD", "JD", "LYD", "LD", "TND", "DT", "OMR", "RO", "دك", "دب", "دا", "دأ", "دل", "دت", "رع" };

    /// <summary>Banyaknya angka di belakang koma.</summary>
    public static int Decimals(string symbol) => InThousandths.Contains(string.Concat(symbol.Where(char.IsLetter))) ? 3 : 2;

    /// <summary>"Rp 25.000", "$25", atau "25 zł": letak simbolnya mengikuti kebiasaan bahasanya.</summary>
    /// <param name="plus">Pemasukan ditulis dengan tanda tambah.</param>
    public static string Format(decimal amount, string symbol, bool plus = false)
    {
        string minus = Culture.NumberFormat.NegativeSign, sign = amount < 0 ? minus : plus && amount > 0 ? minus.Replace('-', '+') : "", number = Math.Abs(amount).ToString(amount % 1 == 0 ? "N0" : "N" + Decimals(symbol), Culture);
        return Culture.NumberFormat.CurrencyPositivePattern is 1 or 3 ? $"{sign}{number}{(L.IsRightToLeft ? L.RightMark : "")}\u00A0{symbol}" : $"{sign}{symbol}{(symbol.Length > 1 ? " " : "")}{number}";
    }

    /// <summary>Bentuk pendek untuk ruang sempit: "1,2 jt", "350 rb".</summary>
    public static string Short(decimal amount)
    {
        decimal a = Math.Abs(amount);
        var (scale, unit) = a >= 1_000_000_000 ? (1_000_000_000m, T(" M")) : a >= 1_000_000 ? (1_000_000m, T(" jt")) : a >= 10_000 ? (1_000m, T(" rb")) : (1m, "");
        return (amount < 0 ? "-" : "") + (a / scale).ToString(scale == 1 ? "N0" : "0.#", Culture) + unit;
    }
}
