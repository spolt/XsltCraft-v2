using System.Text;
using XsltCraft.Application.Ai.Source;

namespace XsltCraft.Application.Ai.Retrieval;

/// <summary>
/// Şablon haritası: her görünür satırın etiketi ve beslendiği alanlar, satır numarasıyla
/// ("1055 Fatura No: ← n1:Invoice/cbc:ID"). Yer bulunamadığında modelin nereye bakacağını seçmesi içindir.
/// </summary>
internal static class XsltMap
{
    public static string Build(XsltNodeIndex index, int maxChars)
    {
        var rows = new SortedDictionary<int, (List<string> Labels, List<string> Fields, string Kind)>();
        (List<string> Labels, List<string> Fields, string Kind) Row(XsltNode node)
        {
            var anchor = RowOf(node);
            if (!rows.TryGetValue(anchor.StartLine, out var row))
                rows[anchor.StartLine] = row = ([], [], anchor.Name);
            return row;
        }

        foreach (var l in index.Labels)
        {
            var row = Row(l.Node);
            if (row.Labels.Count < 6) row.Labels.Add(l.Text.Length > 60 ? l.Text[..58] + "…" : l.Text);
        }
        foreach (var r in index.Refs)
        {
            if (r.Node.Name is "xsl:template" or "xsl:for-each" or "xsl:apply-templates" or "xsl:variable")
            {
                var row = Row(r.Node);
                var text = $"{r.Node.Name[4..]} {r.Attribute}={Shorten(r.Value)}";
                if (row.Fields.Count < 5) row.Fields.Add(text);
            }
            else if (r.Attribute == "select" && r.Node.Name is "xsl:value-of" or "xsl:copy-of")
            {
                var row = Row(r.Node);
                var text = Shorten(r.Value);
                if (row.Fields.Count < 5 && !row.Fields.Contains(text)) row.Fields.Add(text);
            }
            else if (r.Attribute is "id" && r.Node.Name is "table" or "div")
            {
                Row(r.Node).Labels.Add($"<{r.Node.Name} id={r.Value}>");
            }
        }

        var sb = new StringBuilder();
        foreach (var (line, row) in rows)
        {
            if (row.Labels.Count == 0 && row.Fields.Count == 0) continue;
            var text = $"{line} {string.Join(" | ", row.Labels)}{(row.Fields.Count > 0 ? " ← " + string.Join(", ", row.Fields) : "")}";
            if (sb.Length + text.Length > maxChars) { sb.Append("… (harita kısaltıldı)\n"); break; }
            sb.Append(text).Append('\n');
        }
        return sb.ToString();
    }

    private static XsltNode RowOf(XsltNode node)
    {
        for (var n = node; n is not null; n = n.Parent)
            if (n.Name is "tr" or "xsl:template" or "xsl:for-each" or "xsl:variable" or "div" or "p" or "table") return n;
        return node;
    }

    private static string Shorten(string value)
    {
        var v = XsltNodeIndex.Squash(value);
        return v.Length > 70 ? "…" + v[^66..] : v;
    }
}
