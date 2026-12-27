using System.Text;
using System.Text.RegularExpressions;

namespace XsltCraft.Application.Ai.Source;

/// <summary>
/// XSLT'nin modele gösterilen hâli: satır numaraları özgün dosyayla aynıdır; gömülü görseller ve küçültülmüş kod
/// <c>[[GORSEL_1]]</c> / <c>[[KOD_1]]</c> yer tutucusuna iner (token israfı ve gizlilik), ortak girinti atılır.
/// Yer tutucular düzenleme uygulanırken <see cref="Expand"/> ile özgün içeriğe geri çevrilir.
/// </summary>
internal sealed partial class XsltModelView
{
    private const int MinBase64 = 120;
    private const int MaxLineChars = 480;
    private const int KeepHead = 200;
    private const int KeepTail = 60;
    private const int MaxIndent = 24;

    private readonly record struct Elision(int Start, int End, string Token);

    private readonly XsltNodeIndex _index;
    private readonly List<Elision> _elided;
    private readonly Dictionary<string, string> _originals = new(StringComparer.Ordinal);

    public XsltModelView(XsltNodeIndex index)
    {
        _index = index;
        _elided = FindElided(index);
    }

    /// <summary>Yer tutucuları özgün içerikle değiştirir; belgeye ait olmayan yer tutucu olduğu gibi kalır.</summary>
    public string Expand(string text)
    {
        if (!text.Contains("[[", StringComparison.Ordinal)) return text;
        return PlaceholderRe().Replace(text, m => _originals.TryGetValue(m.Value, out var original) ? original : m.Value);
    }

    /// <summary>Açılmış hâlinin uzunluğu; aynı görselin yüzlerce kez yazıldığı metin açılmadan önce elenir.</summary>
    public long ExpandedLength(string text) => !text.Contains("[[", StringComparison.Ordinal) ? text.Length
        : text.Length + PlaceholderRe().Matches(text).Sum(m => _originals.TryGetValue(m.Value, out var original) ? (long)original.Length : 0);

    /// <summary>Metinde bu belgeye ait olmayan (modelin uydurduğu) yer tutucu var mı?</summary>
    public bool HasUnknownPlaceholder(string text) =>
        text.Contains("[[", StringComparison.Ordinal) && PlaceholderRe().Matches(text).Any(m => !_originals.ContainsKey(m.Value));

    /// <summary>Aralık, modele gösterilmeyen bir içeriğin (gömülü görsel, küçültülmüş kod) ortasına mı düşüyor?</summary>
    public bool IsInsideElided(int start, int end)
    {
        var at = FirstEndingAfter(start);
        return at < _elided.Count && _elided[at].Start <= start && end <= _elided[at].End && end - start < _elided[at].End - _elided[at].Start;
    }

    /// <summary>Aralığın yer tutucuya inmeyen kısmının uzunluğu (yazmadan önce ucuz üst sınır).</summary>
    public int VisibleChars(int start, int end)
    {
        var chars = end - start;
        for (var i = FirstEndingAfter(start); i < _elided.Count && _elided[i].Start < end; i++)
            chars -= Math.Min(_elided[i].End, end) - Math.Max(_elided[i].Start, start);
        return chars;
    }

    /// <summary>[start, end) aralığını "satır| metin" biçiminde yazar; boş satırlar atlanır.</summary>
    public string Render(int start, int end)
    {
        var rows = new List<(int Line, int Level, string Text)>();
        var firstLine = _index.LineOf(start);
        var lastLine = _index.LineOf(Math.Max(start, end - 1));
        for (var line = firstLine; line <= lastLine; line++)
        {
            var ls = _index.LineStart(line);
            var le = _index.LineEnd(line);
            // Uzun (küçültülmüş) satırda yalnız istenen aralık gösterilir; normal satır bütünüyle.
            if (_index.IsLongLine(line))
            {
                ls = Math.Max(ls, start);
                le = Math.Max(ls, Math.Min(le, end));
            }
            var text = Elide(ls, le);
            if (string.IsNullOrWhiteSpace(text)) continue;
            var level = ls == _index.LineStart(line) ? IndentLevel(text) : rows.Count > 0 ? rows[^1].Level : 0;
            foreach (var piece in SplitLong(text.Trim())) rows.Add((line, level, piece));
        }
        if (rows.Count == 0) return string.Empty;

        var min = rows.Min(r => r.Level);
        var sb = new StringBuilder();
        foreach (var (line, level, text) in rows)
            sb.Append(line).Append("| ").Append(' ', Math.Min(level - min, MaxIndent)).Append(text).Append('\n');
        return sb.ToString();
    }

    public string RenderLines(int from, int to) => Render(_index.LineStart(from), _index.LineEnd(to));

    /// <summary>Metnin tamamı, satır numarasız; yalnız gömülü içerik yer tutucuya iner.</summary>
    public string Shorten() => Elide(0, _index.Source.Length);

    /// <summary>Girinti düzeyi: sekme ya da dört boşluk bir düzeydir; modele düzey başına tek boşluk gider.</summary>
    private static int IndentLevel(string text)
    {
        var columns = 0;
        foreach (var c in text)
        {
            if (c == '\t') columns += 4;
            else if (c == ' ') columns++;
            else break;
        }
        return columns / 4;
    }

    private string Elide(int from, int to)
    {
        StringBuilder? sb = null;
        var cursor = from;
        for (var i = FirstEndingAfter(from); i < _elided.Count && _elided[i].Start < to; i++)
        {
            var (start, end, token) = _elided[i];
            sb ??= new StringBuilder();
            if (start >= from) sb.Append(_index.Source, cursor, start - cursor).Append(token);
            cursor = Math.Min(end, to);
        }
        if (sb is null) return _index.Source[from..to];
        if (cursor < to) sb.Append(_index.Source, cursor, to - cursor);
        return sb.ToString();
    }

    private int FirstEndingAfter(int offset)
    {
        int low = 0, high = _elided.Count;
        while (low < high)
        {
            var mid = (low + high) / 2;
            if (_elided[mid].End <= offset) low = mid + 1;
            else high = mid;
        }
        return low;
    }

    /// <summary>Tek satıra sıkıştırılmış XSLT okunabilsin diye uzun satır etiket sınırlarından bölünür.</summary>
    private static IEnumerable<string> SplitLong(string line)
    {
        if (line.Length <= MaxLineChars) { yield return line; yield break; }
        var from = 0;
        while (line.Length - from > MaxLineChars)
        {
            var cut = line.LastIndexOf('<', from + MaxLineChars - 1, MaxLineChars - 1);
            if (cut <= from) break;
            yield return line[from..cut];
            from = cut;
        }
        yield return line[from..];
    }

    private List<Elision> FindElided(XsltNodeIndex index)
    {
        var s = index.Source;
        var images = new List<(int Start, int End, bool Image)>();
        foreach (Match m in Base64Re().Matches(s))
        {
            var g = m.Groups["b"];
            var end = g.Index + g.Length;
            while (end > g.Index && char.IsWhiteSpace(s[end - 1])) end--;
            if (end - g.Index >= MinBase64) images.Add((g.Index, end, true));
        }

        // Etiketsiz uzun satır parçaları (küçültülmüş JS/CSS): baş ve son kalır, ortası yer tutucu olur.
        var spans = new List<(int Start, int End, bool Image)>(images);
        var next = 0;
        for (var line = 1; line <= index.LineCount; line++)
        {
            if (!index.IsLongLine(line)) continue;
            var ls = index.LineStart(line);
            var le = index.LineEnd(line);
            for (var from = ls; from < le;)
            {
                var lt = s.IndexOf('<', from + 1, le - from - 1);
                var to = lt < 0 ? le : lt;
                while (next < images.Count && images[next].End <= from) next++;
                var hasImage = next < images.Count && images[next].Start < to;
                if (to - from > MaxLineChars && !hasImage) spans.Add((from + KeepHead, to - KeepTail, false));
                from = to;
            }
        }

        var result = new List<Elision>();
        int image = 0, code = 0;
        foreach (var (start, end, isImage) in spans.OrderBy(x => x.Start))
        {
            if (result.Count > 0 && start < result[^1].End) continue;
            var token = isImage ? $"[[GORSEL_{++image}]]" : $"[[KOD_{++code}]]";
            _originals[token] = s[start..end];
            result.Add(new Elision(start, end, token));
        }
        return result;
    }

    [GeneratedRegex(@";base64,(?<b>[A-Za-z0-9+/=\s]{120,})|(?<![A-Za-z0-9+/=])(?<b>[A-Za-z0-9+/]{300,}={0,2})")]
    private static partial Regex Base64Re();

    [GeneratedRegex(@"\[\[(?:GORSEL|KOD)_\d+\]\]")]
    private static partial Regex PlaceholderRe();
}
