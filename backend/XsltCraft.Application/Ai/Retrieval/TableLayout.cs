using System.Text;
using System.Text.RegularExpressions;

using XsltCraft.Application.Ai.Edits;
using XsltCraft.Application.Ai.Source;

namespace XsltCraft.Application.Ai.Retrieval;

/// <summary>
/// Tablonun satırları ve satırın hücreleri (koşulla sarılı olanlar dahil, iç tablolar hariç) ile yer bildiren isteklerde
/// modele verilen sıra bilgisi.
/// </summary>
internal static partial class TableLayout
{
    private const int MaxListed = 45;
    private const int MaxLabel = 60;
    private const int MaxTag = 70;
    private const string MoveNote = "to change the order write MOVE blocks with these lines, never retype the content";
    private const int MaxPlaces = 3;

    private static readonly HashSet<string> Boxes = ["table", "tr", "td", "th", "div", "fieldset", "p"];

    public static List<XsltNode> CellsOf(XsltNode row) => Members(row, n => n.Name is "td" or "th");

    public static List<XsltNode> RowsOf(XsltNode table) => Members(table, n => n.Name == "tr");

    /// <summary>Elemanın içinde durduğu tablo parçası: hücre için satır, satır için tablo; tablo dışındaysa <c>null</c>.</summary>
    public static string? PartAround(XsltNode? node) => AncestorOrSelf(node, n => n.Name is "table" or "tr" or "td" or "th")?.Name;

    /// <summary>Elemanın tablodaki türü: satır (<c>tr</c>), hücre (<c>td</c>) ya da içerik (boş); koşul ve döngü içindekinin türündedir.</summary>
    public static string KindOf(XsltNode node) => node.Name switch
    {
        "tr" => "tr",
        "td" or "th" => "td",
        _ when node.Name.StartsWith("xsl:", StringComparison.Ordinal) => node.Children.Select(KindOf).FirstOrDefault(k => k.Length > 0) ?? string.Empty,
        _ => string.Empty,
    };

    /// <summary>
    /// Yer değiştiren ya da yere göre ekleyen isteklerde ("en üste", "X'ten sonra"): bulunan yerin satır/hücre kardeşleri
    /// ve onu saran kutular, satır numaralarıyla. İstek yer bildirmiyorsa boş döner.
    /// </summary>
    /// <param name="reference">İsteğin yer olarak gösterdiği bölümler ("toplamların üstüne").</param>
    public static string DescribeOrder(XsltNodeIndex index, LocateResult located, IEnumerable<LocatedBlock> reference, string question)
    {
        if (!OrderRe().IsMatch(TurkishText.Fold(question)) || located.Blocks.Count == 0) return string.Empty;
        var asked = TurkishText.Stems(question).ToHashSet(StringComparer.Ordinal);
        if (located.Columns.Count > 0)
            return List(index, "cells of the header row, left to right", CellsOf(TableRowOf(located.Columns[0].Header)!), c => LabelOf(index, c, asked))
                + string.Concat(located.Columns.SelectMany(c => c.Values).Select(TableRowOf).OfType<XsltNode>().Distinct().Take(MaxPlaces)
                    .Select(r => List(index, "cells of a value row, left to right, one for each header cell", CellsOf(r), c => FieldOf(index, c) ?? LabelOf(index, c, asked))));

        var row = located.Blocks.Select(b => RowOf(index, b.Node)).FirstOrDefault(r => r is not null);
        var rows = row is not null && AncestorOrSelf(row, n => n.Name == "table") is { } table
            ? List(index, $"rows of the table that holds line {row.StartLine}, top to bottom", RowsOf(table), r => LabelOf(index, r, asked) + ConditionOf(index, r))
            : string.Empty;
        return rows + Containers(index, located.Blocks.Take(MaxPlaces).Concat(reference).DistinctBy(b => b.Node), asked);
    }

    private static string List(XsltNodeIndex index, string what, List<XsltNode> members, Func<XsltNode, string> describe)
    {
        if (members.Count < 2 || members.Any(m => index.IsLongLine(m.StartLine))) return string.Empty;
        var sb = new StringBuilder("<order note=\"").Append(what).Append("; ").Append(MoveNote).Append("\">\n");
        foreach (var m in members.Take(MaxListed)) sb.Append(m.StartLine).Append(' ').Append(describe(m)).Append('\n');
        return sb.Append("first place: BEFORE ").Append(SlotLine(members[0])).Append(" · last place: AFTER ").Append(SlotLine(members[^1])).Append("\n</order>\n").ToString();
    }

    /// <summary>
    /// "İlk satır olsun", "en sona taşı": taşınan satır (hücre) tablosunun (satırının) ucuna gelmediyse o uçtaki satır numarası.
    /// </summary>
    public static int? MissedEdge(XsltNodeIndex index, IReadOnlyList<ResolvedEdit> edits, bool last)
    {
        var kind = edits.Where(e => e.Moved).Select(e => index.Nodes.FirstOrDefault(n => n.Start >= e.Start)).OfType<XsltNode>().Select(KindOf).FirstOrDefault();
        if (string.IsNullOrEmpty(kind)) return null;
        foreach (var placed in edits.Where(e => e.Start == e.End))
        {
            if (AncestorOrSelf(index.InnermostAt(placed.Start), n => n.Name == (kind == "tr" ? "table" : "tr")) is not { } container) continue;
            var others = (kind == "tr" ? RowsOf(container) : CellsOf(container)).Where(m => !edits.Any(e => e.Moved && e.Start <= m.Start && m.End <= e.End)).ToList();
            if (others.Count > 0 && (last ? others[^1].End > placed.Start : others[0].Start < placed.Start)) return SlotLine(last ? others[^1] : others[0]);
        }
        return null;
    }

    /// <summary>Satırı (hücreyi) saran koşul ve döngülerin en dışındakinin satırı: "en sona" son koşulun içi değil, arkasıdır.</summary>
    private static int SlotLine(XsltNode member)
    {
        while (member.Parent is { } parent && parent.Name.StartsWith("xsl:", StringComparison.Ordinal) && parent.Name != "xsl:template") member = parent;
        return member.StartLine;
    }

    private static string Containers(XsltNodeIndex index, IEnumerable<LocatedBlock> blocks, HashSet<string> asked)
    {
        var sb = new StringBuilder();
        foreach (var node in blocks.Select(b => b.Node).Where(n => !index.IsLongLine(n.StartLine)))
        {
            var chain = new List<string>();
            for (var n = node; n is not null; n = n.Parent)
                if (Boxes.Contains(n.Name)) chain.Add($"{n.StartLine} {Clip(XsltNodeIndex.Squash(index.Source[n.Start..n.TagEnd]), MaxTag)}");
            chain.Reverse();
            if (chain.Count > 0) sb.Append("line ").Append(node.StartLine).Append(" \"").Append(LabelOf(index, node, asked)).Append("\" is inside: ").AppendJoin(" › ", chain).Append('\n');
        }
        return sb.Length == 0 ? string.Empty : $"<containers note=\"to move or swap a whole box, use the line of the box, not of its content\">\n{sb}</containers>\n";
    }

    /// <summary>Soruda geçen yazı, yoksa ilk yazı: koşula göre başka ad basan satır ("Toplam Arttırım" / "Toplam İskonto") sorulan adıyla görünür.</summary>
    private static string LabelOf(XsltNodeIndex index, XsltNode node, HashSet<string> asked) =>
        Clip(index.LabelsIn(node).MaxBy(l => TurkishText.Stems(l.Text).Count(asked.Contains))?.Text ?? "(no text)", MaxLabel);

    private static string? FieldOf(XsltNodeIndex index, XsltNode cell) =>
        index.RefsIn(cell).Where(r => r.Attribute == "select").Select(r => FieldPathRe().Match(r.Value)).FirstOrDefault(m => m.Success)?.Value;

    private static string ConditionOf(XsltNodeIndex index, XsltNode row)
    {
        var node = row.Parent;
        while (node is not null && node.Name is not ("table" or "xsl:if" or "xsl:when")) node = node.Parent;
        return node is not null && index.RefsOf(node).FirstOrDefault(r => r.Attribute == "test") is { } test ? $" [only if {Clip(test.Value, MaxTag)}]" : string.Empty;
    }

    private static string Clip(string s, int max) => s.Length <= max ? s : s[..max] + "…";

    /// <summary>Satırı saran koşulun üstündeki <c>tr</c>, tabloyu yerleştiren dış tablonundur; önce içteki satıra bakılır.</summary>
    private static XsltNode? RowOf(XsltNodeIndex index, XsltNode node) =>
        (node.Name is "tr" or "td" or "th" ? null : index.Nodes.FirstOrDefault(n => n.Name == "tr" && node.Contains(n))) ?? TableRowOf(node);

    private static XsltNode? TableRowOf(XsltNode cell) => AncestorOrSelf(cell, n => n.Name == "tr");

    private static XsltNode? AncestorOrSelf(XsltNode? node, Func<XsltNode, bool> wanted)
    {
        while (node is not null && !wanted(node)) node = node.Parent;
        return node;
    }

    private static List<XsltNode> Members(XsltNode container, Func<XsltNode, bool> isMember)
    {
        var members = new List<XsltNode>();
        void Walk(XsltNode node)
        {
            foreach (var child in node.Children)
            {
                if (isMember(child)) members.Add(child);
                else if (child.Name is not ("table" or "tr")) Walk(child);
            }
        }
        Walk(container);
        return members;
    }

    [GeneratedRegex(@"\b(?:yer(?:i|ini|leri|lerini)? degis|tasi|sira(?:si|yi|la)|ust(?:e|te|un)|alt(?:a|ta|in)|basa|basin|sona|sonun|ilk|once|sonra|arasin|yanin|sag(?:a|da|in)|sol(?:a|da|un))")]
    private static partial Regex OrderRe();

    [GeneratedRegex(@"[\w:./]*cbc:\w+")]
    private static partial Regex FieldPathRe();
}
