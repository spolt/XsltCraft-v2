using System.Net;
using System.Text;

using XsltCraft.Application.Validation.Safety;

namespace XsltCraft.Application.Ai.Source;

/// <summary>
/// XSLT metninin toleranslı dizini: eleman ağacı, görünen etiketler ve XPath başvuruları, hepsi satır numarasıyla.
/// Tek geçişlik doğrusal tarayıcıdır (XmlReader değil): kullanıcı düzenlerken bozulmuş dosyada da çalışır — hatayı
/// sormak için AI'ya gelen dosya çoğu zaman bozuktur. Yalnız konum bulmak içindir; XSLT burada çalıştırılmaz.
/// </summary>
internal sealed class XsltNodeIndex
{
    // Bu sınırlardan sonrası dizinlenmez; gerçek şablonlar birkaç bin elemandır.
    private const int MaxNodes = 60_000;
    private const int MaxDepth = XsltSafetyRules.MaxElementDepth;
    private const int MaxRefChars = 4_000;
    private const int MaxLabelChars = 400;
    private const int LongLineChars = 480;
    /// <summary>GİB'in karekod verisi için belirlediği eleman adı.</summary>
    public const string QrDataId = "qrvalue";

    private static readonly HashSet<string> RefAttributes = ["select", "test", "match", "name", "id", "class", "use", "mode", "src", "alt"];

    private readonly int[] _lineStarts;
    private readonly Lazy<ILookup<XsltNode, XsltRef>> _refsByNode;
    private readonly Lazy<IReadOnlyList<XsltNode>> _qrData;

    public string Source { get; }
    public IReadOnlyList<XsltNode> Nodes { get; }
    public IReadOnlyList<XsltLabel> Labels { get; }
    public IReadOnlyList<XsltRef> Refs { get; }
    /// <summary>Metnin sonunda hâlâ açık elemanlar, içten dışa.</summary>
    public IReadOnlyList<XsltNode> Unclosed { get; }
    /// <summary>Eşi olmayan ya da sırası yanlış bir kapanış etiketi var.</summary>
    public bool HasStrayClosing { get; }
    public int LineCount => _lineStarts.Length;

    /// <summary>Karekodun ekranda görünmeyen verisi ({"no":"…","ettn":"…"}); görünen alanların adlarını tekrarlar.</summary>
    public IReadOnlyList<XsltNode> QrData => _qrData.Value;

    /// <summary>Koşula uyan elemanlar ve bütün torunları (tek geçiş).</summary>
    public HashSet<XsltNode> TreesOf(Func<XsltNode, bool> isRoot)
    {
        var members = new HashSet<XsltNode>();
        foreach (var n in Nodes)
            if ((n.Parent is { } parent && members.Contains(parent)) || isRoot(n)) members.Add(n);
        return members;
    }

    private XsltNodeIndex(string source, int[] lineStarts, List<XsltNode> nodes, List<XsltLabel> labels, List<XsltRef> refs, OpenElements open)
    {
        Source = source;
        _lineStarts = lineStarts;
        Nodes = nodes;
        Labels = labels;
        Refs = refs;
        HasStrayClosing = open.HasStrayClosing;
        Unclosed = open.CloseAll(source.Length);
        _refsByNode = new(() => refs.ToLookup(r => r.Node));
        _qrData = new(() => [.. refs.Where(r => r.Attribute == "id" && r.Value.Trim().Equals(QrDataId, StringComparison.OrdinalIgnoreCase)).Select(r => r.Node)]);
    }

    public int LineOf(int offset) => LineAt(_lineStarts, offset);

    public int LineStart(int line) => _lineStarts[Math.Clamp(line, 1, LineCount) - 1];

    /// <summary>Satırın bitiş ofseti (satır sonu karakterleri hariç).</summary>
    public int LineEnd(int line)
    {
        var end = line >= LineCount ? Source.Length : _lineStarts[line];
        while (end > LineStart(line) && Source[end - 1] is '\n' or '\r') end--;
        return end;
    }

    public string Line(int line) => Source[LineStart(line)..LineEnd(line)];

    /// <summary>Küçültülmüş (tek satıra sıkıştırılmış) kod; satır numarası burada yer göstermez.</summary>
    public bool IsLongLine(int line) => LineEnd(line) - LineStart(line) > LongLineChars;

    /// <summary>Satırdaki ilk boşluk olmayan karakterin ofseti.</summary>
    public int ContentStart(int line)
    {
        var at = LineStart(line);
        var end = LineEnd(line);
        while (at < end && char.IsWhiteSpace(Source[at])) at++;
        return at;
    }

    /// <summary>Ofseti kapsayan en içteki eleman.</summary>
    public XsltNode? InnermostAt(int offset)
    {
        XsltNode? best = null;
        foreach (var n in Nodes)
        {
            if (n.Start > offset) break;
            if (offset < n.End) best = n;
        }
        return best;
    }

    public bool IsBlank(int start, int end) => end <= start || Source.AsSpan(start, end - start).IsWhiteSpace();

    /// <summary>Elemanın içinde ne eleman ne yazı var.</summary>
    public bool IsEmpty(XsltNode node) => node.Children.Count == 0 && IsBlank(node.TagEnd, Source.LastIndexOf("</", node.End - 1, StringComparison.Ordinal));

    /// <summary>Elemanın içinde yalnız bu çocuk mu var (başka eleman ya da yazı yok)?</summary>
    public bool WrapsOnly(XsltNode wrapper, XsltNode child)
    {
        var closing = Source.LastIndexOf("</", wrapper.End - 1, StringComparison.Ordinal);
        return wrapper.Children.Count == 1 && closing >= child.End && IsBlank(wrapper.TagEnd, child.Start) && IsBlank(child.End, closing);
    }

    /// <summary>Elemanın kendi öznitelikleri.</summary>
    public IEnumerable<XsltRef> RefsOf(XsltNode node) => _refsByNode.Value[node];

    /// <summary>Eleman ve torunlarındaki başvurular (belge sırasıyla).</summary>
    public IEnumerable<XsltRef> RefsIn(XsltNode node) => Within(Refs, r => r.Node.Start, node);

    /// <summary>Eleman ve torunlarındaki görünen metinler (belge sırasıyla).</summary>
    public IEnumerable<XsltLabel> LabelsIn(XsltNode node) => Within(Labels, l => l.Offset, node);

    private static IEnumerable<T> Within<T>(IReadOnlyList<T> items, Func<T, int> offset, XsltNode node)
    {
        int low = 0, high = items.Count;
        while (low < high)
        {
            var mid = (low + high) / 2;
            if (offset(items[mid]) < node.Start) low = mid + 1;
            else high = mid;
        }
        for (var i = low; i < items.Count && offset(items[i]) < node.End; i++) yield return items[i];
    }

    public static XsltNodeIndex Build(string source)
    {
        var lineStarts = LineStarts(source);
        var nodes = new List<XsltNode>();
        var labels = new List<XsltLabel>();
        var refs = new List<XsltRef>();
        var open = new OpenElements(lineStarts);

        var i = 0;
        while (i < source.Length && nodes.Count < MaxNodes && open.Depth < MaxDepth)
        {
            var lt = source.IndexOf('<', i);
            if (lt < 0) break;
            if (lt > i && open.Top is { } container) AddLabel(source, i, lt, container, labels, lineStarts);

            if (Starts(source, lt, "<!--")) { i = After(source, "-->", lt + 4); continue; }
            if (Starts(source, lt, "<![CDATA[")) { i = After(source, "]]>", lt + 9); continue; }
            if (Starts(source, lt, "<?")) { i = After(source, "?>", lt + 2); continue; }
            if (Starts(source, lt, "<!")) { i = After(source, ">", lt + 2); continue; }

            var closing = Starts(source, lt, "</");
            var name = ReadName(source, closing ? lt + 2 : lt + 1);
            if (name.Length == 0) { i = lt + 1; continue; }
            var tagEnd = TagEnd(source, lt);
            i = tagEnd;
            if (closing) { open.Close(name, tagEnd); continue; }

            var node = new XsltNode
            {
                Name = name,
                Start = lt,
                TagEnd = tagEnd,
                StartLine = LineAt(lineStarts, lt),
                Parent = open.Top,
                End = tagEnd,
                EndLine = LineAt(lineStarts, tagEnd - 1),
            };
            node.Parent?.Children.Add(node);
            nodes.Add(node);
            ReadRefs(source, lt + 1 + name.Length, tagEnd, node, refs, lineStarts);
            if (source[tagEnd - 1] != '>' || source[tagEnd - 2] != '/') open.Push(node);
        }

        return new XsltNodeIndex(source, lineStarts, nodes, labels, refs, open);
    }

    /// <summary>Açık elemanlar; ada göre sayaç, eşi olmayan kapanışta yığını taramayı önler.</summary>
    private sealed class OpenElements(int[] lineStarts)
    {
        private readonly Stack<XsltNode> _stack = new();
        private readonly Dictionary<string, int> _counts = new(StringComparer.Ordinal);

        public int Depth => _stack.Count;
        public XsltNode? Top => _stack.Count > 0 ? _stack.Peek() : null;
        public bool HasStrayClosing { get; private set; }

        public void Push(XsltNode node)
        {
            _stack.Push(node);
            _counts[node.Name] = _counts.GetValueOrDefault(node.Name) + 1;
        }

        /// <summary>Eşi olmayan kapanış yok sayılır; arada kapanmamış elemanlar bu kapanışla birlikte kapanır.</summary>
        public void Close(string name, int end)
        {
            HasStrayClosing |= Top?.Name != name;
            if (_counts.GetValueOrDefault(name) == 0) return;
            while (Pop(end) is { } node && node.Name != name) { }
        }

        /// <summary>Kapanmamış elemanlar (bozuk dosya) metnin sonuna kadar uzanır.</summary>
        public List<XsltNode> CloseAll(int end)
        {
            var unclosed = new List<XsltNode>();
            while (Pop(end) is { } node) unclosed.Add(node);
            return unclosed;
        }

        private XsltNode? Pop(int end)
        {
            if (!_stack.TryPop(out var node)) return null;
            _counts[node.Name]--;
            node.End = end;
            node.EndLine = LineAt(lineStarts, Math.Max(node.Start, end - 1));
            return node;
        }
    }

    private static void AddLabel(string s, int from, int to, XsltNode node, List<XsltLabel> labels, int[] lineStarts)
    {
        if (node.Name is "script" or "style" or "xsl:param" or "xsl:output" or "xsl:choose" or "xsl:stylesheet") return;
        var start = from;
        while (start < to && char.IsWhiteSpace(s[start])) start++;
        if (start >= to || to - start > 4 * MaxLabelChars) return;
        var text = Squash(WebUtility.HtmlDecode(s[start..to]));
        if (text.Count(char.IsLetter) < 2 || text.Length > MaxLabelChars) return;
        labels.Add(new XsltLabel(text, start, LineAt(lineStarts, start), node));
    }

    private static void ReadRefs(string s, int from, int tagEnd, XsltNode node, List<XsltRef> refs, int[] lineStarts)
    {
        var i = from;
        while (i < tagEnd)
        {
            var eq = s.IndexOf('=', i, tagEnd - i);
            if (eq < 0) return;
            var nameEnd = eq;
            while (nameEnd > i && char.IsWhiteSpace(s[nameEnd - 1])) nameEnd--;
            var nameStart = nameEnd;
            while (nameStart > i && !char.IsWhiteSpace(s[nameStart - 1])) nameStart--;
            var q = eq + 1;
            while (q < tagEnd && char.IsWhiteSpace(s[q])) q++;
            if (q >= tagEnd || s[q] is not ('"' or '\'')) { i = eq + 1; continue; }
            var close = s.IndexOf(s[q], q + 1, tagEnd - q - 1);
            if (close < 0) return;
            if (close - q < MaxRefChars && s[nameStart..nameEnd] is var name && RefAttributes.Contains(name))
                refs.Add(new XsltRef(name, s[(q + 1)..close], LineAt(lineStarts, nameStart), node));
            i = close + 1;
        }
    }

    /// <summary>Boşluk dizilerini (bölünmez boşluk dahil) tek boşluğa indirir.</summary>
    internal static string Squash(string s)
    {
        var sb = new StringBuilder(s.Length);
        foreach (var c in s)
        {
            if (!char.IsWhiteSpace(c)) sb.Append(c);
            else if (sb.Length > 0 && sb[^1] != ' ') sb.Append(' ');
        }
        return sb.ToString().TrimEnd();
    }

    private static int LineAt(int[] lineStarts, int offset)
    {
        var idx = Array.BinarySearch(lineStarts, offset);
        return (idx >= 0 ? idx : ~idx - 1) + 1;
    }

    private static bool Starts(string s, int at, string token) => string.CompareOrdinal(s, at, token, 0, token.Length) == 0;

    private static int After(string s, string token, int from)
    {
        var at = from <= s.Length ? s.IndexOf(token, from, StringComparison.Ordinal) : -1;
        return at < 0 ? s.Length : at + token.Length;
    }

    private static string ReadName(string s, int at)
    {
        var end = at;
        while (end < s.Length && (char.IsLetterOrDigit(s[end]) || s[end] is ':' or '-' or '_' or '.')) end++;
        return s[at..end];
    }

    /// <summary>
    /// Etiketin bittiği ofset ('&gt;' dahil). Tırnak içindeki '&gt;' atlanır. '&lt;' hiçbir etikette yasal değildir:
    /// görülürse tırnak ya da '&gt;' unutulmuştur; etiket ilk '&gt;'de (yoksa orada) bitmiş sayılır, kalan dosya kaybolmaz.
    /// </summary>
    private static int TagEnd(string s, int lt)
    {
        var quote = '\0';
        var firstGt = -1;
        for (var i = lt + 1; i < s.Length; i++)
        {
            var c = s[i];
            if (c == '<') return firstGt >= 0 ? firstGt + 1 : i;
            if (c == '>')
            {
                if (quote == '\0') return i + 1;
                if (firstGt < 0) firstGt = i;
            }
            else if (quote != '\0') { if (c == quote) quote = '\0'; }
            else if (c is '"' or '\'') quote = c;
        }
        return firstGt >= 0 ? firstGt + 1 : s.Length;
    }

    private static int[] LineStarts(string s)
    {
        var starts = new List<int> { 0 };
        for (var i = 0; i < s.Length; i++)
            if (s[i] == '\n') starts.Add(i + 1);
        return [.. starts];
    }
}
