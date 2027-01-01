namespace Lekuk.Core.Search;

/// <summary>Jenis hasil pencarian; urutannya juga urutan kelompoknya.</summary>
public enum ResultKind { Answer, Command, App, Setting, Page, Folder, File, Web }

/// <param name="Kind">Null untuk hasil terbaik, yang berdiri sendiri di paling atas.</param>
/// <param name="Hidden">Masih ada sebanyak ini yang belum ditampilkan.</param>
public sealed record ResultGroup<T>(ResultKind? Kind, IReadOnlyList<T> Items, int Hidden);

/// <summary>Menyusun hasil pencarian menjadi satu yang terbaik, lalu kelompok menurut jenisnya.</summary>
public static class ResultGroups
{
    public const int Most = 20;

    public static int Usual(ResultKind kind) => kind switch { ResultKind.App or ResultKind.File => 5, ResultKind.Setting or ResultKind.Page or ResultKind.Folder => 3, _ => Most };

    /// <param name="open">Kelompok yang diminta ditampilkan lebih banyak.</param>
    /// <param name="keep">Hasil terbaik yang sudah dilihat pengguna, supaya tidak bertukar tempat saat berkas menyusul.</param>
    public static List<ResultGroup<T>> Build<T>(IReadOnlyCollection<T> all, Func<T, ResultKind> kind, Func<T, int> score, IReadOnlySet<ResultKind> open, T? keep = null) where T : class
    {
        var groups = new List<ResultGroup<T>>();
        var best = keep is not null && all.Contains(keep) ? keep : all.Where(r => kind(r) != ResultKind.Web).MaxBy(score);
        if (best is not null) groups.Add(new(null, [best], 0));
        foreach (var part in all.Where(r => !ReferenceEquals(r, best)).GroupBy(kind).OrderBy(g => g.Key))
        {
            T[] sorted = [.. part.OrderByDescending(score)];
            T[] shown = [.. sorted.Take(open.Contains(part.Key) ? Most : Usual(part.Key))];
            groups.Add(new(part.Key, shown, Math.Min(sorted.Length, Most) - shown.Length));
        }
        return groups;
    }
}
