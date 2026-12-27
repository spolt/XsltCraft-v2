using System.Text;
using System.Text.RegularExpressions;

using XsltCraft.Application.Ai.Edits;
using XsltCraft.Application.Ai.Retrieval;
using XsltCraft.Application.Ai.Source;

namespace XsltCraft.Application.Ai.Assistant;

/// <summary>
/// Bir soru için şablondan seçilen yerler ve bunların modele yazılışı. Şablonun tamamı gönderilmez: iskelet, soruyla
/// ilgili satırlar ve maskeli XML alan listesi gider; model başka satır isterse <see cref="RenderRequested"/> ile verilir.
/// </summary>
internal sealed partial class TemplateContext
{
    private const int RegionBudget = 10_000;
    private const int MapBudget = 9_000;
    private const int SelectionBudget = 6_000;
    private const int XmlBudget = 3_000;
    private const int XmlSelectionBudget = 2_000;
    private const int RequestedBudget = 9_000;
    private const int RequestedLines = 150;
    private const int MaxRequestedRanges = 4;
    private const int MinSelectionChars = 3;
    private const int MaxSelectionChars = 20_000;
    /// <summary>Bunun altında yer bulunamamış sayılır; bütün şablonun kısa haritası da gönderilir.</summary>
    private const double LowConfidence = 0.45;

    private readonly AssistantTurn _turn;
    private readonly LocateResult _located;
    private readonly (int Start, int End)? _selection;

    public XsltNodeIndex Index { get; }
    public XsltModelView View { get; }
    public IReadOnlyList<ContextRegion> Regions { get; }
    public double Confidence => _located.Confidence;
    /// <summary>İstek karekodun gizli verisiyle ilgili: karekodu anıyor ya da satır, seçim veya imleçle orayı gösteriyor.</summary>
    public bool IsAboutQrData => XsltQuery.Parse(_turn.Question).NamesQr || _located.Blocks.Any(b => Index.QrData.Any(qr => qr.Contains(b.Node)));

    private TemplateContext(AssistantTurn turn, XsltNodeIndex index)
    {
        _turn = turn;
        Index = index;
        View = new XsltModelView(index);
        _selection = FindSelection(index, turn.XsltSelection, turn.XsltCursorLine);
        var changed = turn.History.LastOrDefault(m => !m.FromUser && m.Lines is { Count: > 0 })?.Lines;
        _located = XsltLocator.Locate(index, turn.Question, new LocateHints
        {
            PreviousQuestions = [.. turn.History.Where(m => m.FromUser).Select(m => m.Content)],
            ChangedLines = changed ?? [],
            Selected = _selection is { } s ? Enclosing(index, s.Start, s.End) : null,
            CursorLine = turn.XsltCursorLine,
        });
        Regions = XsltContextBuilder.Regions(index, View, _located.Blocks, RegionBudget);
    }

    public static TemplateContext Create(AssistantTurn turn) => new(turn, XsltNodeIndex.Build(turn.Xslt ?? string.Empty));

    /// <summary>İncelenen yerler; tek satıra sıkıştırılmış dosyada satır yer göstermediği için boş döner.</summary>
    public IReadOnlyList<AiContextLines> Lines
    {
        get
        {
            var asked = TurkishText.Stems(_turn.Question).ToHashSet(StringComparer.Ordinal);
            return [.. Regions.Where(r => !Index.IsLongLine(r.StartLine)).Select(r => new AiContextLines(r.StartLine, r.EndLine, LabelOf(r, asked)))];
        }
    }

    /// <summary>Bölgenin adı: soruda geçen yazı, yoksa ilk yazı.</summary>
    private string LabelOf(ContextRegion region, HashSet<string> asked) =>
        Index.Labels.Where(l => l.Offset >= region.Start && l.Offset < region.End)
            .MaxBy(l => TurkishText.Stems(l.Text).Count(asked.Contains)) is { } label ? Clip(label.Text, 40) : string.Empty;

    public string Render()
    {
        // Aynı şablonda art arda sorularda baş kısım (iskelet) değişmez; sağlayıcı önbelleği yeniden kullanır.
        var sb = new StringBuilder();
        sb.Append("<outline note=\"whole template, ").Append(Index.LineCount).Append(" lines\">\n").Append(XsltOutline.Build(Index)).Append("</outline>\n");
        if (!string.IsNullOrWhiteSpace(_turn.Xml))
            sb.Append("<invoice_xml note=\"field paths in the user's document; values are masked\">\n")
                .Append(XmlDigest.Build(_turn.Xml, XmlBudget, RelevantFields())).Append("</invoice_xml>\n");
        if (Confidence < LowConfidence)
            sb.Append("<map note=\"line label ← fields\">\n").Append(XsltMap.Build(Index, MapBudget)).Append("</map>\n");
        sb.Append("<code>\n").Append(XsltContextBuilder.Render(View, Regions)).Append("</code>\n");
        AppendRepeated(sb);
        AppendColumns(sb);
        sb.Append(TableLayout.DescribeOrder(Index, _located, ReferenceBlocks(), _turn.Question));
        AppendSelections(sb);
        return sb.ToString();
    }

    /// <summary>"Notlar toplamların üstüne gelsin": yer olarak gösterilen bölüm asıl aramada öne çıkmayabilir, ayrıca aranır.</summary>
    private IEnumerable<LocatedBlock> ReferenceBlocks() =>
        new RequestIntent(_turn.Question).ReferencePlace is { } place ? XsltLocator.Locate(Index, place).Blocks.Take(2) : [];

    private void AppendRepeated(StringBuilder sb)
    {
        if (_located.Repeated.Count == 0) return;
        sb.Append("<repeated note=\"the request names a text that is printed in many places; if the user means all of them, write one REPLACE ALL for each spelling below\">\n");
        foreach (var (source, count, line) in _located.Repeated.SelectMany(r => r.Forms))
            sb.Append(count).Append("x (first: line ").Append(line).Append(") ").Append(source).Append('\n');
        sb.Append("</repeated>\n");
    }

    private void AppendColumns(StringBuilder sb)
    {
        foreach (var c in _located.Columns)
            sb.Append("<column label=\"").Append(c.Label).Append("\">header cell: line ").Append(c.Header.StartLine)
                .Append(" · value cell: line ").Append(string.Join(", ", c.Values.Select(v => v.StartLine)))
                .Append(" — a change to this column needs an edit block for each of these lines</column>\n");
    }

    private void AppendSelections(StringBuilder sb)
    {
        if (_selection is { } s && View.VisibleChars(s.Start, s.End) <= SelectionBudget)
            sb.Append("<selection note=\"the user has this selected in the editor; words like 'bu', 'burası', 'seçili' mean it. If the request names another place, ignore it\">\n")
                .Append(View.Render(s.Start, s.End)).Append("</selection>\n");
        else if (_turn.XsltCursorLine is { } line && XsltQuery.Parse(_turn.Question).PointsAtCursor)
            sb.Append("<cursor>the user's cursor is on line ").Append(line).Append("</cursor>\n");
        if (!string.IsNullOrWhiteSpace(_turn.XmlSelection))
            sb.Append("<xml_selection note=\"the user selected this part of the XML; values are masked\">\n")
                .Append(XmlMask.Fragment(_turn.XmlSelection, XmlSelectionBudget)).Append("\n</xml_selection>\n");
    }

    /// <summary>Modelin "NEED: 100-180" ile istediği satırlar.</summary>
    public (string Text, IReadOnlyList<AiContextLines> Lines) RenderRequested(IReadOnlyList<(int From, int To)> ranges)
    {
        var sb = new StringBuilder();
        var lines = new List<AiContextLines>();
        foreach (var (wantedFrom, wantedTo) in ranges.Take(MaxRequestedRanges))
        {
            var from = Math.Clamp(wantedFrom, 1, Index.LineCount);
            var to = Math.Clamp(wantedTo, from, Math.Min(from + RequestedLines, Index.LineCount));
            sb.Append("--- lines ").Append(from).Append('–').Append(to).Append('\n');
            if (View.VisibleChars(Index.LineStart(from), Index.LineEnd(to)) is var size && size > 4 * RequestedBudget
                || View.RenderLines(from, to) is var text && sb.Length + text.Length > RequestedBudget)
            {
                sb.Append("(too long to show; ask for fewer lines)\n");
                continue;
            }
            sb.Append(text);
            lines.Add(new AiContextLines(from, to, string.Empty));
        }
        return (sb.ToString(), lines);
    }

    /// <summary>Yerleştirilemeyen blokların gerekçesi ve o satırların gerçek hâli (modele geri bildirim).</summary>
    public string Describe(IReadOnlyList<EditFailure> failures)
    {
        var sb = new StringBuilder();
        foreach (var f in failures.Take(6))
        {
            sb.Append("Block ").Append(f.Block.Kind.ToString().ToUpperInvariant()).Append(' ').Append(f.Block.LineHint).Append(": ").Append(f.Reason).Append(".\n");
            if (f.NearLine is not { } line || line < 1 || line > Index.LineCount || Index.IsLongLine(line)) continue;
            sb.Append("Actual lines there:\n").Append(View.RenderLines(Math.Max(1, line - 3), Math.Min(Index.LineCount, line + 8)));
        }
        return sb.ToString();
    }

    /// <summary>
    /// Başlık satırı ile kalem satırının hücreleri aynı biçimde değişmediyse kolon: tablo derlenir ama hücreler kayar.
    /// </summary>
    public TableColumn? ShiftedColumn(IReadOnlyList<ResolvedEdit> edits)
    {
        foreach (var column in _located.Columns)
        {
            if (CellsAdded(column.Header, edits) is not { } inHeader) continue;
            if (column.Values.Any(v => CellsAdded(v, edits) is { } inValues && (inValues != inHeader || IsMoved(v, edits) != IsMoved(column.Header, edits)))) return column;
        }
        return null;
    }

    private static bool IsMoved(XsltNode cell, IReadOnlyList<ResolvedEdit> edits) => edits.Any(e => e.Moved && e.Start <= cell.Start && cell.End <= e.End);

    /// <summary>Hücrenin satırına eklenen (eksiyse silinen) hücre sayısı; satır bütün olarak yazıldıysa bilinmez.</summary>
    private static int? CellsAdded(XsltNode cell, IReadOnlyList<ResolvedEdit> edits)
    {
        var row = cell;
        while (row.Name != "tr" && row.Parent is { } parent) row = parent;
        var inRow = edits.Where(e => e.End > row.Start && e.Start < row.End).ToList();
        return inRow.Any(e => e.Start <= row.Start || e.End >= row.End || e.NewText.Contains("colspan", StringComparison.OrdinalIgnoreCase))
            ? null
            : inRow.Sum(e => CellRe().Count(e.NewText) - CellRe().Count(e.OldText));
    }

    private HashSet<string> RelevantFields()
    {
        var names = XsltQuery.Parse(_turn.Question).Concepts.SelectMany(c => c.Concept.Names).Select(n => n[(n.LastIndexOfAny(['/', ':']) + 1)..]).ToHashSet(StringComparer.Ordinal);
        foreach (var r in Regions)
            foreach (var x in Index.Refs.Where(x => x.Node.Start >= r.Start && x.Node.Start < r.End))
                names.UnionWith(FieldNameRe().Matches(x.Value).Select(m => m.Value));
        return names;
    }

    /// <summary>Editördeki seçimin şablondaki yeri; aynı metin çok yerdeyse imlece en yakını.</summary>
    private static (int Start, int End)? FindSelection(XsltNodeIndex index, string? selection, int? cursorLine)
    {
        var text = selection?.Trim() ?? string.Empty;
        if (text.Length is < MinSelectionChars or > MaxSelectionChars) return null;
        var source = index.Source;
        if (!source.Contains(text, StringComparison.Ordinal))
            text = text.ReplaceLineEndings(source.Contains("\r\n", StringComparison.Ordinal) ? "\r\n" : "\n");
        (int Start, int End)? best = null;
        var bestDistance = int.MaxValue;
        for (var at = source.IndexOf(text, StringComparison.Ordinal); at >= 0; at = source.IndexOf(text, at + text.Length, StringComparison.Ordinal))
        {
            var end = at + text.Length;
            var distance = cursorLine is { } line ? Math.Min(Math.Abs(index.LineOf(at) - line), Math.Abs(index.LineOf(end - 1) - line)) : 0;
            if (distance >= bestDistance) continue;
            (best, bestDistance) = ((at, end), distance);
        }
        return best;
    }

    private static XsltNode? Enclosing(XsltNodeIndex index, int start, int end)
    {
        var node = index.InnermostAt(start);
        while (node is not null && node.End < end) node = node.Parent;
        return node;
    }

    private static string Clip(string s, int max) => s.Length <= max ? s : s[..(max - 1)] + "…";

    [GeneratedRegex(@"<t[dh]\b", RegexOptions.IgnoreCase)]
    private static partial Regex CellRe();

    [GeneratedRegex(@"(?<=\b(?:cbc|cac|n1):)\w+")]
    private static partial Regex FieldNameRe();
}
