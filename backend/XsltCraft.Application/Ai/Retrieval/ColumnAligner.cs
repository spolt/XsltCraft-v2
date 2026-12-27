using XsltCraft.Application.Ai.Source;

namespace XsltCraft.Application.Ai.Retrieval;

/// <summary>
/// Başlık satırı ile kalem satırının hücrelerini eşler. Hücre sayıları koşullu kolonlar yüzünden tutmayabilir;
/// iki satırda aynı <c>xsl:if test</c> ile sarılı ya da başlık yazısı hücrenin alanına uyan ("KDV Oranı" ↔ cbc:Percent)
/// hücreler dayanak alınıp aradakiler sırayla hizalanır.
/// </summary>
internal sealed class ColumnAligner(XsltNodeIndex index)
{
    /// <summary>Hücre başına bir kez hesaplanır; aynı başlık yüzlerce kalem satırıyla karşılaştırılabilir.</summary>
    private readonly Dictionary<XsltNode, (string[] Names, string Fields)> _meanings = [];

    private const int SameCondition = 4;
    private const int SameMeaning = 5;
    private const int BothPlain = 1;
    private const int Mismatch = -2;
    private const int Gap = -1;

    public XsltNode? Align(XsltNode rowA, List<XsltNode> a, XsltNode rowB, List<XsltNode> b, int at)
    {
        var conditionsA = a.Select(c => ConditionOf(index, rowA, c)).ToList();
        var conditionsB = b.Select(c => ConditionOf(index, rowB, c)).ToList();
        var meaningA = a.Select(MeaningOf).ToList();
        var meaningB = b.Select(MeaningOf).ToList();
        int Score(int i, int j) => Pair(conditionsA[i], conditionsB[j]) + (Related(meaningA[i], meaningB[j]) || Related(meaningB[j], meaningA[i]) ? SameMeaning : 0);

        // Aynı koşul ya da aynı anlam tek bir hücreyi gösteriyorsa sıra farklı olsa da eş odur (bazı şablonlarda kolon sırası kaymıştır).
        var best = Enumerable.Range(0, b.Count).Max(j => Score(at, j));
        if (best >= SameCondition && Enumerable.Range(0, b.Count).Count(j => Score(at, j) == best) == 1)
            return b[Enumerable.Range(0, b.Count).First(j => Score(at, j) == best)];

        var score = new int[a.Count + 1, b.Count + 1];
        for (var i = 1; i <= a.Count; i++) score[i, 0] = i * Gap;
        for (var j = 1; j <= b.Count; j++) score[0, j] = j * Gap;
        for (var i = 1; i <= a.Count; i++)
            for (var j = 1; j <= b.Count; j++)
                score[i, j] = Math.Max(score[i - 1, j - 1] + Score(i - 1, j - 1), Math.Max(score[i - 1, j], score[i, j - 1]) + Gap);

        int x = a.Count, y = b.Count;
        while (x > 0 && y > 0)
        {
            if (score[x, y] == score[x - 1, y - 1] + Score(x - 1, y - 1))
            {
                if (x - 1 == at) return b[y - 1];
                x--; y--;
            }
            else if (score[x, y] == score[x - 1, y] + Gap)
            {
                if (x - 1 == at) return null;
                x--;
            }
            else y--;
        }
        return null;
    }

    private (string[] Names, string Fields) MeaningOf(XsltNode cell)
    {
        if (!_meanings.TryGetValue(cell, out var meaning)) _meanings[cell] = meaning = Meaning(index, cell);
        return meaning;
    }

    /// <summary>Hücrenin yazısının işaret ettiği UBL alanları ve hücrede kullanılan XPath'ler.</summary>
    private static (string[] Names, string Fields) Meaning(XsltNodeIndex index, XsltNode cell)
    {
        var text = string.Join(' ', index.LabelsIn(cell).Select(l => l.Text).Take(3));
        var fields = string.Join(' ', index.RefsIn(cell).Where(r => r.Attribute is "select" or "test").Select(r => r.Value));
        var concepts = XsltQuery.Parse(text).Concepts.Where(c => !c.Concept.Scope).ToList();
        var best = concepts.Count == 0 ? 0 : concepts.Max(c => c.Weight);
        return ([.. concepts.Where(c => c.Weight >= best).SelectMany(c => c.Concept.Names)], fields);
    }

    private static bool Related((string[] Names, string Fields) header, (string[] Names, string Fields) value) =>
        header.Fields.Length == 0 && header.Names.Any(n => XsltLocator.HasName(value.Fields, n));

    private static int Pair(string a, string b)
    {
        if (a.Length == 0 && b.Length == 0) return BothPlain;
        if (a == b) return SameCondition;
        return a.Length == 0 || b.Length == 0 ? 0 : Mismatch;
    }

    private static string ConditionOf(XsltNodeIndex index, XsltNode row, XsltNode cell)
    {
        for (var n = cell.Parent; n is not null && !ReferenceEquals(n, row); n = n.Parent)
        {
            if (n.Name is not ("xsl:if" or "xsl:when")) continue;
            // Bütün satırı saran koşul (birden çok hücre) dayanak değildir.
            if (n.Children.Count(c => c.Name is "td" or "th") > 1) continue;
            var tag = index.Source[n.Start..n.TagEnd];
            var at = tag.IndexOf("test=", StringComparison.Ordinal);
            return at < 0 ? string.Empty : XsltNodeIndex.Squash(tag[at..]).Replace(" ", "");
        }
        return string.Empty;
    }
}
