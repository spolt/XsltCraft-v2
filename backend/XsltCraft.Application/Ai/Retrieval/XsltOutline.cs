using System.Text;
using XsltCraft.Application.Ai.Source;

namespace XsltCraft.Application.Ai.Retrieval;

/// <summary>Şablonun iskeleti: template'ler ve gövdedeki ana bloklar, satır aralığı ve ilk etiketleriyle (kısa; her istekte gider).</summary>
internal static class XsltOutline
{
    private const int MaxBlocks = 22;

    public static string Build(XsltNodeIndex index)
    {
        var sb = new StringBuilder();
        var body = index.Nodes.FirstOrDefault(n => n.Name.Equals("body", StringComparison.OrdinalIgnoreCase));
        if (index.Nodes.FirstOrDefault(n => n.Name == "style") is { } style) sb.Append($"{style.StartLine}–{style.EndLine} <style> CSS\n");
        if (body is not null)
        {
            sb.Append($"{body.StartLine}–{body.EndLine} <body>\n");
            foreach (var block in Blocks(body).Take(MaxBlocks))
                sb.Append($" {block.StartLine}–{block.EndLine} <{block.Name}{Id(index, block)}> {Labels(index, block)}\n");
        }
        foreach (var t in index.Nodes.Where(n => n.Name == "xsl:template" && (body is null || !n.Contains(body))).Take(40))
        {
            var r = index.RefsOf(t).Where(r => r.Attribute is "match" or "name").Select(r => $"{r.Attribute}={r.Value}").FirstOrDefault();
            sb.Append($"{t.StartLine}–{t.EndLine} template {r}\n");
        }
        return sb.ToString();
    }

    /// <summary>Gövdeyi saran tek büyük elemanların içine inilerek anlamlı büyüklükteki bloklar bulunur.</summary>
    private static IEnumerable<XsltNode> Blocks(XsltNode body)
    {
        var limit = Math.Max(120, body.Lines / 6);
        var result = new List<XsltNode>();
        void Walk(XsltNode n)
        {
            foreach (var c in n.Children)
            {
                if (c.Name is "script" or "style") continue;
                if (c.Lines > limit && c.Children.Count > 0) Walk(c);
                else if (c.Lines >= 8 && c.Name is "table" or "tr" or "td" or "div" or "xsl:if" or "xsl:for-each" or "xsl:choose") result.Add(c);
            }
        }
        Walk(body);
        return result;
    }

    private static string Id(XsltNodeIndex index, XsltNode node) =>
        index.RefsOf(node).FirstOrDefault(r => r.Attribute == "id") is { } id ? $" id={id.Value}" : string.Empty;

    private static string Labels(XsltNodeIndex index, XsltNode block) =>
        string.Join(", ", index.LabelsIn(block).Where(l => l.Text.Length > 3)
            .Select(l => l.Text.Length > 28 ? l.Text[..26] + "…" : l.Text).Distinct().Take(5));
}
