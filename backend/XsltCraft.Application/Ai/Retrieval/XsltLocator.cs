using System.Text.RegularExpressions;
using XsltCraft.Application.Ai.Source;

namespace XsltCraft.Application.Ai.Retrieval;

/// <summary>Kaynakta istekle ilgili bulunan blok.</summary>
/// <param name="HitLines">Eşleşmenin geçtiği satırlar; uzun blok kısaltılırken bunların çevresi korunur.</param>
internal sealed record LocatedBlock(XsltNode Node, double Score, IReadOnlyList<string> Reasons, IReadOnlyList<int> HitLines);

/// <summary>Şablonda çok yerde geçen bir yazı ve kaynaktaki yazılış biçimleri (toplu değişiklik için).</summary>
internal sealed record RepeatedText(string Text, IReadOnlyList<(string Source, int Count, int FirstLine)> Forms);

/// <summary>İstekte adı geçen tablo kolonu: başlık hücresi ve kalem satırlarındaki değer hücreleri.</summary>
internal sealed record TableColumn(string Label, XsltNode Header, IReadOnlyList<XsltNode> Values);

/// <summary>Sorunun dışında yer gösteren ipuçları.</summary>
internal sealed record LocateHints
{
    /// <summary>Sohbetteki önceki sorular (en yeni sonda); "onu da kırmızı yap" gibi takiplerde yer oradan bulunur.</summary>
    public IReadOnlyList<string> PreviousQuestions { get; init; } = [];
    /// <summary>Son değişikliğin güncel satırları.</summary>
    public IReadOnlyList<int> ChangedLines { get; init; } = [];
    /// <summary>Editörde seçili yeri saran eleman.</summary>
    public XsltNode? Selected { get; init; }
    public int? CursorLine { get; init; }
}

/// <param name="Confidence">0–1; düşükse yer, şablon haritasıyla modele sorulur.</param>
internal sealed record LocateResult(IReadOnlyList<LocatedBlock> Blocks, double Confidence, IReadOnlyList<RepeatedText> Repeated, IReadOnlyList<TableColumn> Columns);

/// <summary>
/// Soruya karşılık gelen kod bloklarını modelsiz bulur: görünen etiketler (Türkçe köklerle), UBL sözlüğü,
/// tırnaklı ifade, doğrudan ad ve satır numarası. Aynı değişkeni/şablonu paylaşan bloklar da eklenir —
/// başlık ve değer hücresi gibi birlikte değişmesi gereken parçalar bu bağla bir araya gelir.
/// </summary>
internal sealed partial class XsltLocator(XsltNodeIndex index)
{
    private const double MinScore = 1.2;
    private const double RelativeCut = 0.3;
    private const int MaxBlocks = 14;
    private const int MaxColumnMates = 6;
    /// <summary>Hücre eşleme karesel; bundan geniş satır ve bundan çok aday satır gerçek bir kalem tablosu değildir.</summary>
    private const int MaxRowCells = 200;
    private const int MaxRowsTried = 200;
    private const int MaxPhrases = 10;
    /// <summary>Bu puanın altında soru kendi başına yer göstermiyor sayılır (takip sorusu, "burayı…").</summary>
    private const double WeakScore = 4;
    private const double SureScore = 9;

    private sealed class Hits
    {
        public double Best;
        public double Others;
        public readonly List<string> Reasons = [];
        public readonly SortedSet<int> Lines = [];
    }

    private readonly Dictionary<XsltNode, Hits> _hits = [];
    private readonly ColumnAligner _aligner = new(index);
    private readonly Lazy<HashSet<XsltNode>> _qrData = new(() => index.TreesOf(index.QrData.Contains));
    /// <summary>Kalem döngüsünün ya da kalem şablonunun içindeki elemanlar.</summary>
    private readonly Lazy<HashSet<XsltNode>> _lineScope = new(() => ScopeOf(index, r => r.Attribute is "select" or "match" && r.Value.Contains("Line", StringComparison.Ordinal)));

    public static LocateResult Locate(XsltNodeIndex index, string question, LocateHints? hints = null)
    {
        hints ??= new LocateHints();
        var query = XsltQuery.Parse(question);
        var locator = new XsltLocator(index);
        locator.Search(query);
        var own = locator._hits.Count == 0 ? 0 : locator._hits.Values.Max(h => h.Best);

        // Seçim varsa "bunu" onu gösterir; yoksa önceki sorunun yeri kastediliyordur.
        if (hints.Selected is null && hints.PreviousQuestions.Count > 0 && (query.IsFollowUp || own < WeakScore))
        {
            foreach (var (line, i) in hints.ChangedLines.Take(6).Select((l, i) => (l, i)))
                locator.HitLine(line, Math.Max(own, 8) + 1 - i * 0.1, $"satır {line}: az önce değiştirildi");
            locator.Search(XsltQuery.Parse(hints.PreviousQuestions[^1]), 0.6);
        }
        if (hints.Selected is null && hints.CursorLine is { } cursor && query.PointsAtCursor)
            locator.HitLine(cursor, own < WeakScore ? 9 : WeakScore, $"satır {cursor}: imleç burada");
        return locator.Rank(query, hints.Selected);
    }

    private double _weight = 1;
    /// <summary>Karekod sorulmadıysa gizli verisi aranmaz: "ETTN satırı" karekodun içindeki "ettn" değildir.</summary>
    private bool _skipQrData;

    private void Search(XsltQuery query, double weight = 1)
    {
        _weight = weight;
        _skipQrData = !query.NamesQr;
        ByLine(query);
        ByLabel(query);
        ByPhrase(query);
        ByConcept(query);
        ByName(query.Names);
        ByVisual(query);
        ByPosition(query);
        _weight = 1;
    }

    /// <param name="pointed">Yer satır numarası ya da imleçle gösterildi.</param>
    private void Hit(XsltNode node, double score, string reason, bool pointed = false)
    {
        if (_skipQrData && !pointed && IsQrData(node)) return;
        score *= _weight;
        var anchor = AnchorOf(node);
        if (!_hits.TryGetValue(anchor, out var h)) _hits[anchor] = h = new Hits();
        (h.Best, h.Others) = score > h.Best ? (score, h.Others + h.Best) : (h.Best, h.Others + score);
        if (h.Reasons.Count < 4 && !h.Reasons.Contains(reason)) h.Reasons.Add(reason);
        if (h.Lines.Count < 12) h.Lines.Add(node.StartLine);
    }

    private void ByLine(XsltQuery q)
    {
        foreach (var line in q.Lines.Take(6)) HitLine(line, 12, $"satır {line}");
    }

    private void HitLine(int line, double score, string reason)
    {
        if (line >= 1 && line <= index.LineCount && index.InnermostAt(index.ContentStart(line)) is { } node) Hit(node, score, reason, pointed: true);
    }

    private bool IsQrData(XsltNode node) => _qrData.Value.Contains(node);

    private void ByLabel(XsltQuery q)
    {
        if (index.Labels.Count == 0) return;
        var stems = index.Labels.Select(l => TurkishText.Stems(l.Text)).ToList();
        var df = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var set in stems) foreach (var s in set.Distinct()) df[s] = df.GetValueOrDefault(s) + 1;

        for (var i = 0; i < stems.Count; i++)
        {
            var label = stems[i];
            if (label.Count is 0 or > 25) continue;
            var sequence = XsltQuery.IndexOf(q.AllStems, label) >= 0;
            var matched = label.Distinct().Where(s => sequence ? !IsWeak(s) : q.Stems.Contains(s)).ToList();
            if (matched.Count == 0) continue;
            var content = Math.Max(1, label.Count(s => !TurkishText.IsStop(s)));
            var strong = matched.Any(s => !TurkishText.IsGeneric(s));
            if (!strong && !sequence && matched.Count < 2 && q.Stems.Count > 1) continue;
            var idf = matched.Sum(s => Math.Log(1 + (double)index.Labels.Count / df[s]) * (TurkishText.IsGeneric(s) ? 0.5 : 1));
            var coverage = Math.Min(1.0, (double)matched.Count / content);
            var score = idf * (0.35 + 0.65 * coverage) * (sequence ? 1.7 : 1);
            Hit(index.Labels[i].Node, score, $"etiket \"{Short(index.Labels[i].Text)}\"");
        }

        static bool IsWeak(string s) => s.Length < 2;
    }

    private void ByPhrase(XsltQuery q)
    {
        foreach (var phrase in q.Phrases.Take(MaxPhrases))
        {
            var folded = TurkishText.Fold(phrase);
            foreach (var label in index.Labels)
                if (TurkishText.Fold(label.Text).Contains(folded, StringComparison.Ordinal))
                    Hit(label.Node, 9, $"metin \"{Short(phrase)}\"");
            foreach (var r in index.Refs)
                if (TurkishText.Fold(r.Value).Contains(folded, StringComparison.Ordinal))
                    Hit(r.Node, 5, $"ifade \"{Short(phrase)}\"");
        }
    }

    private void ByConcept(XsltQuery q)
    {
        var scopes = q.Concepts.Where(c => c.Concept.Scope).ToList();
        var fields = q.Concepts.Where(c => !c.Concept.Scope).ToList();
        var wanted = scopes.SelectMany(s => s.Concept.Names).ToArray();
        var others = UblLexicon.Concepts.Where(c => c.Scope && scopes.All(s => s.Concept != c)).SelectMany(c => c.Names).ToArray();

        var inWanted = scopes.Count > 0 && fields.Count > 0 ? ScopeOf(index, r => Names(r, wanted)) : [];
        var inOthers = scopes.Count > 0 && fields.Count > 0 ? ScopeOf(index, r => Names(r, others)) : [];

        foreach (var (concept, weight, trigger) in fields)
        {
            foreach (var name in concept.Names)
            {
                var refs = index.Refs.Where(r => HasName(r.Value, name)).ToList();
                if (refs.Count == 0) continue;
                var rarity = 1 / Math.Sqrt(1 + refs.Count / 6.0);
                foreach (var r in refs)
                {
                    var score = 4.5 * weight * rarity;
                    if (scopes.Count > 0)
                        score *= InScope(r, wanted, inWanted) ? 1.6 : InScope(r, others, inOthers) ? 0.25 : 0.7;
                    Hit(r.Node, score, $"{trigger} → {name}");
                }
            }
        }

        // Yalnız taraf sorulduysa ("alıcı bilgileri") tarafın kendisi aranır.
        if (fields.Count > 0) return;
        foreach (var (concept, _, trigger) in scopes)
            foreach (var name in concept.Names)
                foreach (var r in index.Refs.Where(r => HasName(r.Value, name)).Take(60))
                    Hit(r.Node, r.Node.Name is "xsl:for-each" or "xsl:template" ? 3 : 1.4, $"{trigger} → {name}");
    }

    private void ByName(IEnumerable<string> names)
    {
        foreach (var raw in names)
        {
            var name = raw.TrimStart('$', '#', '.');
            var refs = index.Refs.Where(r => HasName(r.Value, name)).ToList();
            foreach (var r in refs) Hit(r.Node, 7 / Math.Sqrt(1 + refs.Count / 8.0), $"ad {raw}");
            foreach (var n in index.Nodes.Where(n => n.Name == raw).Take(40)) Hit(n, 1.5, $"eleman {raw}");
        }
    }

    private void ByVisual(XsltQuery q)
    {
        foreach (var (elements, values) in q.Visuals)
        {
            foreach (var n in index.Nodes.Where(n => elements.Contains(n.Name)).Take(20))
            {
                var attrs = index.Source[n.Start..Math.Min(n.TagEnd, n.Start + 600)];
                var named = values.Any(v => attrs.Contains(v, StringComparison.OrdinalIgnoreCase));
                Hit(n, named ? 9 : 4.5, $"<{n.Name}>");
            }
            foreach (var r in index.Refs)
                if (r.Attribute is "id" or "class" or "src" or "alt" && values.Any(v => r.Value.Contains(v, StringComparison.OrdinalIgnoreCase)))
                    Hit(r.Node, 4, $"{r.Attribute}={Short(r.Value)}");
        }
    }

    /// <summary>"En alta/en üste ekle": çıktının başı ya da sonu.</summary>
    private void ByPosition(XsltQuery q)
    {
        if (!q.AtTop && !q.AtBottom) return;
        var body = index.Nodes.FirstOrDefault(n => n.Name.Equals("body", StringComparison.OrdinalIgnoreCase));
        var blocks = body?.Children.Where(c => c.Name is not ("script" or "style")).ToList();
        if (blocks is not { Count: > 0 }) return;
        var edge = q.AtBottom ? blocks[^1] : blocks[0];
        // Uçtaki blok bütün sayfayı sarıyorsa onun içindeki uca inilir.
        while (edge.Lines > 60 && edge.Children.Where(c => c.Name is not ("script" or "style")).ToList() is { Count: > 0 } inner) edge = q.AtBottom ? inner[^1] : inner[0];
        _hits[edge] = new Hits { Best = 8 };
        _hits[edge].Reasons.Add(q.AtBottom ? $"sayfanın sonu (</body> satır {body!.EndLine})" : $"sayfanın başı (<body> satır {body!.StartLine})");
        _hits[edge].Lines.Add(q.AtBottom ? edge.EndLine : edge.StartLine);
    }

    private LocateResult Rank(XsltQuery query, XsltNode? selected)
    {
        var ranked = _hits
            .Select(h => new LocatedBlock(h.Key, h.Value.Best + 0.35 * Math.Min(h.Value.Others, 2 * h.Value.Best), h.Value.Reasons, [.. h.Value.Lines]))
            .Where(b => b.Score >= MinScore)
            .OrderByDescending(b => b.Score).ThenBy(b => b.Node.Start)
            .ToList();
        var top = ranked.Count == 0 ? 0 : ranked[0].Score;
        var kept = ranked.Where(b => b.Score >= top * RelativeCut).Take(MaxBlocks).ToList();
        // Seçim sıralamayı etkilemez: eski bir seçim, soruda adı geçen yeri listeden düşürmesin.
        if (selected is not null)
        {
            kept.RemoveAll(b => ReferenceEquals(b.Node, selected));
            kept.Insert(0, new LocatedBlock(selected, top + 1, ["kullanıcı editörde burayı seçti"], [selected.StartLine]));
            top = Math.Max(top, SureScore);
        }
        if (kept.Count == 0) return new LocateResult([], 0, Repeated(query), []);
        var columns = AddLinked(kept, query);
        return new LocateResult(kept, Math.Clamp(top / SureScore, 0, 1), Repeated(query), columns);
    }

    private List<RepeatedText> Repeated(XsltQuery q) =>
    [
        .. index.Labels.Where(l => !index.IsLongLine(l.Line))
            .Where(l => TurkishText.Words(l.Text) is { Count: > 0 and <= 4 } words && XsltQuery.IndexOf(q.Words, words) >= 0)
            .GroupBy(l => TurkishText.Fold(l.Text))
            .Where(g => g.Count() >= 4)
            .OrderByDescending(g => g.Count()).Take(3)
            .Select(g => new RepeatedText(g.First().Text,
            [
                .. g.GroupBy(l => index.Line(l.Line).Trim()).Where(f => f.Key.Length < 160)
                    .OrderByDescending(f => f.Count()).Take(5).Select(f => (f.Key, f.Count(), f.Min(l => l.Line))),
            ])),
    ];

    /// <summary>Üst sıradaki blokların bağlı olduğu tanım, kullanım ve sütun hücrelerini ekler.</summary>
    private List<TableColumn> AddLinked(List<LocatedBlock> kept, XsltQuery query)
    {
        var columns = new List<TableColumn>();
        foreach (var block in kept.Take(6).ToList())
        {
            foreach (var (name, uses) in VariablesOf(block.Node))
            {
                foreach (var r in uses.Take(6)) AddLink(kept, r.Node, block.Score * 0.45, $"${name}, satır {block.Node.StartLine} ile ortak");
            }
            foreach (var call in index.RefsIn(block.Node).Where(r => r.Node.Name == "xsl:call-template" && r.Attribute == "name").Take(4))
                if (TemplateNamed(call.Value) is { Chars: < 4_000 } def) AddLink(kept, def, block.Score * 0.4, $"satır {call.Line} bu template'i çağırıyor");
            if (NamedTemplateOf(block.Node) is { } owner)
                foreach (var call in index.Refs.Where(r => r.Node.Name == "xsl:call-template" && r.Value == owner).Take(6))
                    AddLink(kept, call.Node, block.Score * 0.5, $"satır {block.Node.StartLine} buradan çağrılıyor ({owner})");
            if (HeaderCellOf(block.Node) is not { } header || columns.Any(c => ReferenceEquals(c.Header, header))) continue;
            var label = index.LabelsIn(header).First().Text;
            // Puanı düşük kalan başlık, ancak adı soruda aynen geçiyorsa ("X kolonu Y kolonundan sonra gelsin").
            if (block.Score < kept[0].Score * 0.6 && XsltQuery.IndexOf(query.AllStems, TurkishText.Stems(label)) < 0) continue;
            var mates = ColumnMates(header).Take(MaxColumnMates).ToList();
            if (mates.Count == 0) continue;
            columns.Add(new TableColumn(label, header, mates));
            foreach (var cell in mates) AddLink(kept, cell, block.Score * 0.9, $"\"{label}\" kolonunun değer hücresi (başlık satır {header.StartLine})");
        }
        kept.Sort((a, b) => b.Score.CompareTo(a.Score));
        return columns;
    }

    /// <summary>Blok, kalem tablosunun yazılı bir başlık hücresi mi (ya da onu mu sarıyor)?</summary>
    private XsltNode? HeaderCellOf(XsltNode block)
    {
        var cell = block.Name is "td" or "th" ? block : FirstAncestor(block, n => n.Name is "td" or "th") ?? Descendant(block, n => n.Name is "td" or "th");
        if (cell is null || FirstAncestor(cell, n => n.Name == "tr") is not { } row || IsLineRow(row)) return null;
        return index.LabelsIn(cell).Any() ? cell : null;
    }

    private void AddLink(List<LocatedBlock> kept, XsltNode node, double score, string reason)
    {
        var anchor = AnchorOf(node);
        // Bütün satırı saran büyük blok "zaten var" sayılmaz; bağlı hücre kendi gerekçesiyle eklenir.
        var known = kept.FindIndex(k => k.Node.Contains(anchor) && (ReferenceEquals(k.Node, anchor) || k.Node.Lines <= 60));
        if (known >= 0)
        {
            if (kept[known].Reasons.Contains(reason)) return;
            kept[known] = kept[known] with { Score = Math.Max(kept[known].Score, score), Reasons = [reason, .. kept[known].Reasons] };
            return;
        }
        if (!IsQrData(anchor)) kept.Add(new LocatedBlock(anchor, score, [reason], [node.StartLine]));
    }

    private IEnumerable<(string Name, List<XsltRef> Uses)> VariablesOf(XsltNode block)
    {
        var wrappers = new List<XsltNode>();
        for (var n = block.Parent; n is not null && wrappers.Count < 2; n = n.Parent)
        {
            if (n.Name is "tr" or "table" or "xsl:template") break;
            if (n.Name is "xsl:if" or "xsl:when") wrappers.Add(n);
        }
        foreach (var name in wrappers.SelectMany(index.RefsOf).Concat(index.RefsIn(block)).SelectMany(VariableNames).Distinct().Take(6))
            if (_variableUses.Value[name].ToList() is { Count: <= 12 } uses) yield return (name, uses);
    }

    private readonly Lazy<ILookup<string, XsltRef>> _variableUses = new(() =>
        index.Refs.SelectMany(r => VariableNames(r).Distinct().Select(name => (name, r))).ToLookup(x => x.name, x => x.r));

    /// <summary>Başvurunun tanımladığı ya da kullandığı değişkenler.</summary>
    private static IEnumerable<string> VariableNames(XsltRef r) =>
        r.Attribute == "name" && r.Node.Name is "xsl:variable" or "xsl:param" ? [r.Value] : VariableRe().Matches(r.Value).Select(m => m.Groups[1].Value);

    private XsltNode? TemplateNamed(string name) =>
        index.Refs.FirstOrDefault(r => r.Node.Name == "xsl:template" && r.Attribute == "name" && r.Value == name)?.Node;

    private string? NamedTemplateOf(XsltNode node)
    {
        var t = node;
        while (t is not null && t.Name != "xsl:template") t = t.Parent;
        return t is null ? null : index.RefsOf(t).FirstOrDefault(r => r.Attribute == "name")?.Value;
    }

    /// <summary>Başlık hücresinin kalem satırlarındaki karşılığı.</summary>
    private IEnumerable<XsltNode> ColumnMates(XsltNode header)
    {
        var row = FirstAncestor(header, n => n.Name == "tr")!;
        var cells = CellsOf(row);
        if (cells.Count is < 4 or > MaxRowCells || !cells.Contains(header)) yield break;
        foreach (var other in index.Nodes.Where(n => n.Name == "tr" && !ReferenceEquals(n, row) && IsLineRow(n)).Take(MaxRowsTried))
        {
            var otherCells = CellsOf(other);
            // Koşullu kolonlar yüzünden sayılar birebir tutmaz; belirgin farklı tablolar elenir.
            if (otherCells.Count is < 4 or > MaxRowCells || Math.Min(otherCells.Count, cells.Count) < 0.6 * Math.Max(otherCells.Count, cells.Count)) continue;
            if (_aligner.Align(row, cells, other, otherCells, cells.IndexOf(header)) is { } mate) yield return mate;
        }
    }

    private static List<XsltNode> CellsOf(XsltNode row) => TableLayout.CellsOf(row);

    private bool IsLineRow(XsltNode row) => _lineScope.Value.Contains(row);

    private static bool InScope(XsltRef r, string[] names, HashSet<XsltNode> scope) =>
        Names(r, names) || (r.Node.Parent is { } parent && scope.Contains(parent));

    private static bool Names(XsltRef r, string[] names) => names.Any(n => r.Value.Contains(n, StringComparison.Ordinal));

    /// <summary>Başvurusu koşula uyan döngü ve şablonların içindeki elemanlar.</summary>
    private static HashSet<XsltNode> ScopeOf(XsltNodeIndex index, Func<XsltRef, bool> isScope) =>
        index.TreesOf(n => n.Name is "xsl:for-each" or "xsl:template" && index.RefsOf(n).Any(isScope));

    /// <summary>İsabeti taşıyan en küçük anlamlı blok: hücre, satır, koşul, döngü ya da küçük şablon.</summary>
    private static XsltNode AnchorOf(XsltNode node)
    {
        for (var n = node; n is not null; n = n.Parent)
            if (n.Name is "tr" or "td" or "th" or "xsl:if" or "xsl:when" or "xsl:otherwise" or "xsl:for-each" or "xsl:template" or "xsl:variable" or "img" or "style" or "div" or "table" or "li" or "p")
                return n;
        return node;
    }

    private static XsltNode? FirstAncestor(XsltNode node, Func<XsltNode, bool> match)
    {
        for (var n = node.Parent; n is not null; n = n.Parent) if (match(n)) return n;
        return null;
    }

    private static XsltNode? Descendant(XsltNode node, Func<XsltNode, bool> match)
    {
        foreach (var c in node.Children)
        {
            if (match(c)) return c;
            if (Descendant(c, match) is { } found) return found;
        }
        return null;
    }

    internal static bool HasName(string value, string name)
    {
        for (var at = value.IndexOf(name, StringComparison.Ordinal); at >= 0; at = value.IndexOf(name, at + 1, StringComparison.Ordinal))
        {
            var before = at == 0 || !(char.IsLetterOrDigit(value[at - 1]) || value[at - 1] is '_' or '-');
            var end = at + name.Length;
            var after = end >= value.Length || !(char.IsLetterOrDigit(value[end]) || value[end] is '_' or '-');
            if (before && after) return true;
        }
        return false;
    }

    private static string Short(string s) => s.Length <= 40 ? s : s[..38] + "…";

    [GeneratedRegex(@"\$([\w.-]+)")]
    private static partial Regex VariableRe();
}
