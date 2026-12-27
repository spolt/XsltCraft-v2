namespace XsltCraft.Application.Ai.Edits;

/// <summary>
/// Modelin yazdığı satırları belgenin biçimine oturtur: değişmeyen satır özgün hâliyle kalır, yeni satır en yakın
/// değişmeyen satıra göre girintilenir. Modele girinti düzeyi başına tek boşluk gösterildiği için düzey = baştaki boşluk sayısıdır.
/// </summary>
internal static class LineLayout
{
    private const long MaxLcsCells = 4_000_000;

    public static string IndentOf(string line) => line[..(line.Length - line.TrimStart().Length)];

    public static string UnitOf(IEnumerable<string> lines) => lines.Any(l => l.StartsWith('\t')) ? "\t" : "    ";

    /// <summary>Baştaki ve sondaki boş satırları atar.</summary>
    public static List<string> Lines(string text)
    {
        var lines = text.Split('\n').Select(l => l.TrimEnd()).ToList();
        while (lines.Count > 1 && lines[0].Length == 0) lines.RemoveAt(0);
        while (lines.Count > 1 && lines[^1].Length == 0) lines.RemoveAt(lines.Count - 1);
        return lines;
    }

    /// <summary>Yeni eklenen satırlar: en soldaki satır <paramref name="indent"/> girintisine oturur.</summary>
    public static IEnumerable<string> Place(List<string> lines, string indent, string unit)
    {
        var levels = lines.Where(l => l.Length > 0).Select(LevelOf).ToList();
        var min = levels.Min();
        // Model yeni kodu iki ya da dört boşluk girintiyle yazdıysa bir düzey o kadar boşluktur.
        var step = levels.Where(l => l > min).Select(l => l - min).DefaultIfEmpty(1).Min();
        if (levels.Any(l => (l - min) % step != 0)) step = 1;
        return lines.Select(l => l.Length == 0 ? l : indent + Repeat(unit, (LevelOf(l) - min) / step) + l.Trim());
    }

    /// <param name="written">Modelin aradığı satırlar (kırpılmış): yeni metinde de aynen duran satır değişmemiş sayılır.
    /// Yalnız boşluğu farklı yazılan satır ("MüşteriNo" → "Müşteri No") değişmiştir.</param>
    public static List<string> Merge(List<string> oldLines, List<string> newLines, IReadOnlySet<string> written)
    {
        var match = Lcs([.. oldLines.Select(Dense)], [.. newLines.Select(Dense)]);
        var unit = UnitOf(oldLines);
        var baseIndent = IndentOf(oldLines.First(l => l.Trim().Length > 0));
        var baseLevel = LevelOf(newLines.First(l => l.Length > 0));
        var result = new List<string>(newLines.Count);
        for (var i = 0; i < newLines.Count; i++)
        {
            if (match[i] >= 0)
            {
                var (kept, line) = (oldLines[match[i]], newLines[i].Trim());
                result.Add(written.Contains(line) || kept.Trim() == line ? kept : IndentOf(kept) + line);
                baseIndent = IndentOf(oldLines[match[i]]);
                baseLevel = LevelOf(newLines[i]);
                continue;
            }
            var delta = LevelOf(newLines[i]) - baseLevel;
            var indent = delta >= 0 ? baseIndent + Repeat(unit, delta) : baseIndent[..Math.Max(0, baseIndent.Length + delta * unit.Length)];
            result.Add(newLines[i].Length == 0 ? string.Empty : indent + newLines[i].Trim());
        }
        return result;
    }

    private static int LevelOf(string line)
    {
        var n = 0;
        while (n < line.Length && line[n] is ' ' or '\t') n++;
        return n;
    }

    private static string Repeat(string unit, int count) => string.Concat(Enumerable.Repeat(unit, count));

    private static string Dense(string s) => DenseText.Of(s).Text;

    /// <summary>En uzun ortak satır dizisi; her yeni satır için eski satırın sırası ya da -1.</summary>
    private static int[] Lcs(string[] a, string[] b)
    {
        // Baş ve son ortak satırlar ayrılır: gömülü görselin binlerce satırı karesel tabloya girmez.
        int head = 0, tail = 0, shortest = Math.Min(a.Length, b.Length);
        while (head < shortest && a[head].Length > 0 && a[head] == b[head]) head++;
        while (tail < shortest - head && a[^(tail + 1)].Length > 0 && a[^(tail + 1)] == b[^(tail + 1)]) tail++;
        var match = new int[b.Length];
        Array.Fill(match, -1);
        for (var i = 0; i < head; i++) match[i] = i;
        for (var i = 1; i <= tail; i++) match[^i] = a.Length - i;
        var (middleA, middleB) = (a[head..^tail], b[head..^tail]);
        if ((long)middleA.Length * middleB.Length > MaxLcsCells) return match;
        var middle = MiddleLcs(middleA, middleB);
        for (var j = 0; j < middle.Length; j++)
            if (middle[j] >= 0) match[head + j] = head + middle[j];
        return match;
    }

    private static int[] MiddleLcs(string[] a, string[] b)
    {
        var dp = new int[a.Length + 1, b.Length + 1];
        for (var i = a.Length - 1; i >= 0; i--)
            for (var j = b.Length - 1; j >= 0; j--)
                dp[i, j] = a[i].Length > 0 && a[i] == b[j] ? dp[i + 1, j + 1] + 1 : Math.Max(dp[i + 1, j], dp[i, j + 1]);
        var match = new int[b.Length];
        Array.Fill(match, -1);
        for (int i = 0, j = 0; i < a.Length && j < b.Length;)
        {
            if (a[i].Length > 0 && a[i] == b[j]) match[j++] = i++;
            else if (dp[i + 1, j] >= dp[i, j + 1]) i++;
            else j++;
        }
        return match;
    }
}
