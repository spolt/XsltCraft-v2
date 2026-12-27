using System.Text.RegularExpressions;

using XsltCraft.Application.Ai.Retrieval;
using XsltCraft.Application.Ai.Source;

namespace XsltCraft.Application.Ai.Edits;

/// <param name="Node">Yerinden alınacak eleman (onu tek başına saran koşul ve döngülerle).</param>
/// <param name="AfterLine">Elemanın altına yazılacağı satır (0 = dosyanın başı).</param>
/// <param name="AnchorLine">Girintinin alınacağı satır.</param>
internal sealed record MovePlan(XsltNode Node, int AfterLine, int AnchorLine, EditCaution? Caution);

/// <summary>
/// "Bu elemanı şu satırın önüne/arkasına al" dendiğinde gerçekte neyin nereye gideceği. Model çoğu zaman hücrenin içindeki
/// bir satırı ya da koşulun içindeki hücreyi gösterir; taşıma satır ve hücre bütünlüğünü, koşulları ve XPath bağlamını korur.
/// </summary>
internal sealed partial class MoveResolver(XsltNodeIndex index)
{
    private const string NoTarget = "MOVE needs a target line: MOVE <line> BEFORE <line>";
    private const string SharedLine = "the element or the target shares its line with other elements; use SEARCH for that line instead of MOVE";

    public (MovePlan? Plan, string Problem) Resolve(XsltNode named, int? targetLine, bool after)
    {
        if (targetLine is not { } line || line < 1 || line > index.LineCount) return (null, NoTarget);
        var node = SlotOf(named);
        if (index.IsLongLine(line) || !StandsAlone(node)) return (null, SharedLine);

        var target = index.Nodes.FirstOrDefault(n => n.StartLine == line);
        var place = target is null ? null : SlotOf(target);
        var kind = TableLayout.KindOf(node);
        // "AFTER <tr>": elemanın bitişinden sonra; kapsayıcıda (satır için "<table>", içerik için "<td>") ilk çocuk olarak.
        var siblings = after && place is not null && (kind.Length > 0 ? TableLayout.KindOf(place) == kind : place.Name != "body" && Fits(node, kind, index.LineOf(place.End - 1)));
        var above = !after ? (place?.StartLine ?? line) - 1 : siblings ? index.LineOf(place!.End - 1) : line;
        if (!Fits(node, kind, above))
        {
            // Hedef satır aynı türden bir hücrenin (satırın) içindeyse o hücre (satır) kastedilmiştir; "arkasına" ise iki anlama gelir.
            place = kind.Length == 0 ? null : EnclosingOf(kind, line);
            if (place is null || !Fits(node, kind, place.StartLine - 1))
                return (null, $"a <{named.Name}> cannot stand at that place; rows go next to rows, cells next to cells, and everything else inside a cell or outside the table");
            if (after) return (null, $"line {line} is inside the element that opens at line {place.StartLine}; write BEFORE {place.StartLine} or AFTER {place.StartLine}");
            above = place.StartLine - 1;
        }
        if (LostScope(node, above) is { } scope)
            return (null, $"it reads fields relative to {scope}, which are empty at the target; choose a target inside the same loop, or DELETE it and INSERT it with paths that work there");
        return (new(node, above, place?.StartLine ?? line, CautionOf(node, above)), string.Empty);
    }

    /// <summary>Taşıma geçerli ama sayfada bir şey değiştirmiyor ya da elemanı yeni bir koşula (döngüye) bağlıyor.</summary>
    private EditCaution? CautionOf(XsltNode node, int above)
    {
        if (!PrintsBetween(node, above))
            return new($"Moving line {node.StartLine} there changes nothing on the page: nothing is printed between the two places. Choose a target on the far side of the element it should pass.",
                "Taşınan bölümün eski ve yeni yeri arasında görünen bir yazı yok; sayfadaki sıra değişmeyebilir.");
        var current = ConditionsOf(node.Parent).Select(c => c.Rule).ToHashSet(StringComparer.Ordinal);
        if (ConditionsOf(PlaceBelow(above)).LastOrDefault(c => !current.Contains(c.Rule)) is not { Rule: { } rule } added) return null;
        var printed = added.IsLoop ? $"once for every \"{rule}\" and not at all when there is none; that loop" : $"only when \"{rule}\"; that condition";
        return new($"At that place line {node.StartLine} is printed {printed} opens at line {added.Line}. To keep it printed as before, use the target BEFORE {added.Line} or AFTER {added.Line}.",
            added.IsLoop ? $"Taşınan bölüm yeni yerinde şu alan her geçtiğinde yazılır, alan yoksa hiç görünmez: {rule}" : $"Taşınan bölüm yeni yerinde yalnız şu koşulda görünür: {rule}");
    }

    private bool PrintsBetween(XsltNode node, int above)
    {
        var at = above == 0 ? 0 : index.LineEnd(above);
        var (from, to) = at < node.Start ? (at, node.Start) : (node.End, at);
        return index.Labels.Any(l => l.Offset >= from && l.Offset < to)
            || index.Nodes.Any(n => n.Start >= from && n.Start < to && n.Name is "xsl:value-of" or "xsl:apply-templates" or "xsl:call-template" or "xsl:copy-of" or "img");
    }

    /// <summary>Yeri saran koşullar ve döngüler, içten dışa.</summary>
    private IEnumerable<(string Rule, bool IsLoop, int Line)> ConditionsOf(XsltNode? node)
    {
        for (; node is not null; node = node.Parent)
            if (node.Name is "xsl:if" or "xsl:when" or "xsl:for-each" && index.RefsOf(node).FirstOrDefault(r => r.Attribute is "test" or "select") is { } rule)
                yield return (rule.Value, node.Name == "xsl:for-each", node.StartLine);
    }

    /// <summary>Taşımanın birimi: elemanı tek başına saran koşul ya da döngü, her dalında tek eleman olan seçim.</summary>
    private XsltNode SlotOf(XsltNode node)
    {
        if (node.Name is "xsl:when" or "xsl:otherwise" && node.Parent is { Name: "xsl:choose" } whole) node = whole;
        while (node.Parent is { } parent && index.WrapsOnly(parent, node))
        {
            if (parent.Name is "xsl:if" or "xsl:for-each") node = parent;
            else if (parent.Name is "xsl:when" or "xsl:otherwise" && parent.Parent is { Name: "xsl:choose" } choose && choose.Children.All(b => b.Children.Count <= 1)) node = choose;
            else break;
        }
        return node;
    }

    private XsltNode? EnclosingOf(string kind, int line)
    {
        var node = index.InnermostAt(index.ContentStart(line));
        while (node is not null && TableLayout.KindOf(node) != kind) node = node.Parent;
        return node is null ? null : SlotOf(node);
    }

    private bool Fits(XsltNode node, string kind, int above)
    {
        var around = TableLayout.PartAround(PlaceBelow(above));
        return around == TableLayout.PartAround(node.Parent) || kind switch
        {
            "tr" => around == "table",
            "td" => around == "tr",
            _ => around is null or "td" or "th",
        };
    }

    private XsltNode? PlaceBelow(int line) => index.InnermostAt(line == 0 ? 0 : index.LineEnd(line));

    /// <summary>
    /// Göreli XPath okuyan eleman başka bir döngünün (ya da şablonun) altına giderse derlenir ama değeri boş çıkar.
    /// </summary>
    private string? LostScope(XsltNode node, int above)
    {
        var from = ScopesOf(node.Parent);
        return from.Count == 0 || from.SequenceEqual(ScopesOf(PlaceBelow(above))) || !ReadsRelativeFields(node) ? null : from[0];
    }

    private List<string> ScopesOf(XsltNode? node)
    {
        var scopes = new List<string>();
        for (; node is not null; node = node.Parent)
            if (node.Name is "xsl:for-each" or "xsl:for-each-group" or "xsl:template") scopes.Add(XsltNodeIndex.Squash(index.Source[node.Start..node.TagEnd]));
        return scopes;
    }

    private bool ReadsRelativeFields(XsltNode node) =>
        index.RefsIn(node).Any(r => r.Attribute is "select" or "test" && RelativePathRe().IsMatch(PredicateRe().Replace(r.Value, string.Empty)) && !IsInLoopOf(node, r.Node));

    private static bool IsInLoopOf(XsltNode node, XsltNode inner)
    {
        for (var n = inner.Parent; n is not null && node.Contains(n); n = n.Parent)
            if (n.Name == "xsl:for-each") return true;
        return false;
    }

    private bool StandsAlone(XsltNode node) =>
        index.IsBlank(index.LineStart(node.StartLine), node.Start) && index.IsBlank(node.End, index.LineEnd(index.LineOf(node.End - 1)));

    /// <summary>Kökten ("/", "//") ya da değişkenden başlamayan alan yolu.</summary>
    [GeneratedRegex(@"^(?:\.$|@)|(?<![\w/:$.\-'])(?:\.{1,2}/)*(?:cac|cbc|ext|n1):")]
    private static partial Regex RelativePathRe();

    [GeneratedRegex(@"\[[^\]]*\]")]
    private static partial Regex PredicateRe();
}
