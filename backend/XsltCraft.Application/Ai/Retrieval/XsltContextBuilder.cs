using System.Text;

using XsltCraft.Application.Ai.Source;

namespace XsltCraft.Application.Ai.Retrieval;

/// <summary>Modele giden kaynak aralığı [Start, End) ve satırları (uçlar dahil).</summary>
/// <param name="Path">Bölgeyi saran şablon/döngü/koşul zinciri.</param>
/// <param name="Why">Bölgenin neden seçildiği; modele ipucu olarak yazılır.</param>
internal sealed record ContextRegion(int Start, int End, int StartLine, int EndLine, string Path, string Why);

/// <summary>
/// Bulunan blokları çevresiyle genişletir, uzun olanları kısaltır, birleştirir ve bütçeye sığdırır. Aralıklar satır
/// başı/sonuna yaslanır; tek satıra sıkıştırılmış dosyada satır her şeyi kapsadığından elemanın kendi aralığı kullanılır.
/// </summary>
internal static class XsltContextBuilder
{
    private const int GrowBelowChars = 700;
    private const int GrowMaxChars = 3_200;
    private const int GrowMaxSource = 40_000;
    private const int FoldAboveLines = 70;
    private const int FoldHead = 14;
    private const int FoldTail = 6;
    private const int FoldAround = 7;
    private const int MergeGapLines = 4;
    private const int MergeGapChars = 2_000;
    private const int MaxWhyChars = 160;

    private sealed record Piece(int Start, int End, XsltNode Node, string Why);

    public static List<ContextRegion> Regions(XsltNodeIndex index, XsltModelView view, IEnumerable<LocatedBlock> blocks, int budget)
    {
        var taken = new List<Piece>();
        var used = 0;
        foreach (var block in blocks)
        {
            var why = string.Join("; ", block.Reasons.Take(3));
            var needed = Math.Min(block.Node.End, index.LineEnd(Math.Min(block.Node.StartLine + 3, index.LineCount)));
            var known = taken.FindIndex(t => t.Start <= block.Node.Start && t.End >= needed);
            if (known >= 0)
            {
                if (taken[known].Why.Length < MaxWhyChars && !taken[known].Why.Contains(why, StringComparison.Ordinal))
                    taken[known] = taken[known] with { Why = $"{taken[known].Why}; satır {block.Node.StartLine}: {why}" };
                continue;
            }
            var node = Grow(view, block.Node);
            foreach (var (from, to) in Fold(node, block.HitLines))
            {
                var start = index.IsLongLine(from) ? Math.Max(node.Start, index.LineStart(from)) : index.LineStart(from);
                var end = index.IsLongLine(to) ? Math.Max(start, Math.Min(node.End, index.LineEnd(to))) : index.LineEnd(to);
                if (view.VisibleChars(start, end) > GrowMaxSource) continue;
                var cost = view.Render(start, end).Length;
                if (used + cost > budget) continue;
                used += cost;
                taken.Add(new Piece(start, end, node, why));
            }
        }
        return Merge(index, taken);
    }

    private static XsltNode Grow(XsltModelView view, XsltNode node)
    {
        var best = node;
        while (best.Parent is { } parent && parent.Name is not ("xsl:stylesheet" or "xsl:transform" or "body" or "html"))
        {
            if (view.VisibleChars(parent.Start, parent.End) > GrowMaxSource) break;
            if (view.Render(best.Start, best.End).Length >= GrowBelowChars) break;
            if (view.Render(parent.Start, parent.End).Length > GrowMaxChars) break;
            best = parent;
        }
        return best;
    }

    /// <summary>Uzun blokta baş, son ve eşleşen satırların çevresi kalır; aradaki satırlar gösterilmez.</summary>
    private static List<(int From, int To)> Fold(XsltNode node, IReadOnlyList<int> hits)
    {
        if (node.Lines <= FoldAboveLines) return [(node.StartLine, node.EndLine)];
        var spans = new List<(int From, int To)> { (node.StartLine, node.StartLine + FoldHead) };
        spans.AddRange(hits.Where(h => h >= node.StartLine && h <= node.EndLine).Select(h => (Math.Max(node.StartLine, h - FoldAround), Math.Min(node.EndLine, h + FoldAround))));
        spans.Add((node.EndLine - FoldTail, node.EndLine));
        var merged = new List<(int From, int To)>();
        foreach (var s in spans.OrderBy(s => s.From))
        {
            if (merged.Count > 0 && s.From <= merged[^1].To + MergeGapLines) merged[^1] = (merged[^1].From, Math.Max(merged[^1].To, s.To));
            else merged.Add(s);
        }
        return merged;
    }

    private static List<ContextRegion> Merge(XsltNodeIndex index, List<Piece> pieces)
    {
        var result = new List<ContextRegion>();
        foreach (var (start, end, node, why) in pieces.OrderBy(p => p.Start))
        {
            var startLine = index.LineOf(start);
            var endLine = index.LineOf(Math.Max(start, end - 1));
            if (result.Count > 0 && startLine <= result[^1].EndLine + MergeGapLines && start <= result[^1].End + MergeGapChars)
            {
                var last = result[^1];
                var joined = last.Why.Contains(why, StringComparison.Ordinal) ? last.Why : $"{last.Why}; {why}";
                result[^1] = last with { End = Math.Max(last.End, end), EndLine = Math.Max(last.EndLine, endLine), Why = joined };
                continue;
            }
            result.Add(new ContextRegion(start, end, startLine, endLine, PathOf(index, node, startLine), why));
        }
        return result;
    }

    private static string PathOf(XsltNodeIndex index, XsltNode node, int from)
    {
        var parts = new List<string>();
        for (var n = from > node.StartLine ? node : node.Parent; n is not null; n = n.Parent)
        {
            if (n.Name is not ("xsl:template" or "xsl:for-each" or "xsl:if" or "table" or "div")) continue;
            var hint = index.RefsOf(n).FirstOrDefault(r => r.Attribute is "id" or "match" or "name" or "select" or "test");
            var text = hint is null ? n.Name : $"{n.Name}[{hint.Attribute}={(hint.Value.Length > 50 ? hint.Value[..48] + "…" : hint.Value)}]";
            parts.Add($"{text} satır {n.StartLine}–{n.EndLine}");
        }
        parts.Reverse();
        return string.Join(" › ", parts.TakeLast(3));
    }

    public static string Render(XsltModelView view, IReadOnlyList<ContextRegion> regions)
    {
        var sb = new StringBuilder();
        foreach (var r in regions)
        {
            sb.Append("--- lines ").Append(r.StartLine).Append('–').Append(r.EndLine);
            if (r.Why.Length > 0) sb.Append(" | why: ").Append(r.Why);
            if (r.Path.Length > 0) sb.Append(" | inside: ").Append(r.Path);
            sb.Append('\n').Append(view.Render(r.Start, r.End));
        }
        return sb.ToString();
    }
}
