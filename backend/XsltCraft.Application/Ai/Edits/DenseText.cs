namespace XsltCraft.Application.Ai.Edits;

/// <summary>
/// Metnin boşluksuz hâli ve her karakterin özgün konumu; model girintiyi değiştirse de satırlar bulunur.
/// "&amp;gt;" ile "&gt;" aynı sayılır, modeller ikisini karıştırır.
/// </summary>
internal sealed class DenseText
{
    private const string Gt = "&gt;";
    private readonly string _source;
    private readonly int[] _starts;

    public string Text { get; }

    private DenseText(string source, string text, int[] starts)
    {
        _source = source;
        Text = text;
        _starts = starts;
    }

    public static DenseText Of(string source)
    {
        var chars = new char[source.Length];
        var starts = new int[source.Length];
        var count = 0;
        for (var i = 0; i < source.Length; i++)
        {
            if (char.IsWhiteSpace(source[i])) continue;
            var entity = IsGt(source, i);
            chars[count] = entity ? '>' : source[i];
            starts[count++] = i;
            if (entity) i += Gt.Length - 1;
        }
        return new DenseText(source, new string(chars, 0, count), starts);
    }

    /// <summary>Boşluksuz metindeki [at, at+length) aralığının özgün karşılığı.</summary>
    public (int Start, int End) SpanOf(int at, int length)
    {
        var last = _starts[at + length - 1];
        return (_starts[at], last + (IsGt(_source, last) ? Gt.Length : 1));
    }

    private static bool IsGt(string s, int at) => s[at] == '&' && string.CompareOrdinal(s, at, Gt, 0, Gt.Length) == 0;
}
