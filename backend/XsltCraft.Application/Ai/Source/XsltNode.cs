namespace XsltCraft.Application.Ai.Source;

/// <summary>Kaynak metindeki bir eleman (satırlar 1 tabanlı, uçlar dahil).</summary>
internal sealed class XsltNode
{
    public required string Name { get; init; }
    public required int Start { get; init; }
    public required int TagEnd { get; init; }
    public required int StartLine { get; init; }
    public XsltNode? Parent { get; init; }
    public List<XsltNode> Children { get; } = [];
    public int End { get; set; }
    public int EndLine { get; set; }
    public int Lines => EndLine - StartLine + 1;
    public int Chars => End - Start;

    /// <summary>Kendisi ya da torunu mu? Aralıklar iç içe olduğundan konum karşılaştırması yeter.</summary>
    public bool Contains(XsltNode other) => other.Start >= Start && other.Start < End;
}

/// <summary>Şablonda ekranda görünen sabit metin (ör. "Fatura No:").</summary>
internal sealed record XsltLabel(string Text, int Offset, int Line, XsltNode Node);

/// <summary>XPath ya da ad taşıyan öznitelik (select/test/match/name…).</summary>
internal sealed record XsltRef(string Attribute, string Value, int Line, XsltNode Node);
