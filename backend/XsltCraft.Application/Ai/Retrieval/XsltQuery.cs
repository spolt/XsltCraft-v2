using System.Text.RegularExpressions;
using XsltCraft.Application.Ai.Source;

namespace XsltCraft.Application.Ai.Retrieval;

internal sealed record ConceptHit(UblConcept Concept, double Weight, string Trigger);

/// <summary>Kullanıcı sorusunun arama terimlerine çözülmüş hâli.</summary>
internal sealed partial class XsltQuery
{
    public required IReadOnlyList<string> Words { get; init; }
    public required IReadOnlyList<string> AllStems { get; init; }
    public required IReadOnlySet<string> Stems { get; init; }
    public required IReadOnlyList<string> Phrases { get; init; }
    public required IReadOnlyList<string> Names { get; init; }
    public required IReadOnlyList<int> Lines { get; init; }
    public required IReadOnlyList<ConceptHit> Concepts { get; init; }
    public required IReadOnlyList<(string[] Elements, string[] Values)> Visuals { get; init; }
    /// <summary>Yeri kendisi söylemeyen takip isteği ("onu da kırmızı yap", "vazgeçtim, mavi olsun").</summary>
    public required bool IsFollowUp { get; init; }
    /// <summary>Yeri imleçle gösteren istek ("buraya bir satır ekle", "bu satırı kaldır").</summary>
    public required bool PointsAtCursor { get; init; }
    public required bool AtTop { get; init; }
    public required bool AtBottom { get; init; }
    public bool NamesQr => Visuals.Any(v => v.Values.Contains(XsltNodeIndex.QrDataId));

    public static XsltQuery Parse(string question)
    {
        var all = TurkishText.Stems(question);
        var content = all.Where(s => !TurkishText.IsStop(s)).ToHashSet(StringComparer.Ordinal);
        var folded = TurkishText.Fold(question);
        return new XsltQuery
        {
            Words = TurkishText.Words(question),
            AllStems = all,
            Stems = content,
            Phrases = [.. PhraseRe().Matches(question).Select(m => XsltNodeIndex.Squash(m.Groups["p"].Value)).Where(p => p.Length >= 2).Distinct()],
            Names = [.. NameRe().Matches(question).Select(m => m.Value).Distinct()],
            Lines = [.. LineRe().Matches(XsltNodeIndex.Squash(folded)).Select(m => int.Parse((m.Groups["a"].Success ? m.Groups["a"] : m.Groups["b"]).Value))],
            Concepts = MatchConcepts(all),
            Visuals = [.. UblLexicon.Visuals.Where(v => v.Triggers.Any(t => IndexOf(all, TurkishText.Stems(t)) >= 0)).Select(v => (v.Elements, v.Values))],
            IsFollowUp = content.Count == 0 || all.Any(s => s is "onu" or "bunu" or "sunu" or "onun" or "bunun" or "onlar" or "bunla" or "oraya" or "orada" or "aynis" or "vazge"),
            PointsAtCursor = CursorRe().IsMatch(folded),
            AtTop = BottomTopRe().Match(folded) is { Success: true } top && top.Groups["ust"].Success,
            AtBottom = BottomTopRe().Matches(folded).Any(m => m.Groups["alt"].Success),
        };
    }

    private static List<ConceptHit> MatchConcepts(List<string> stems)
    {
        var raw = new List<(UblConcept C, string Trigger, int At, int Len)>();
        foreach (var concept in UblLexicon.Concepts)
        {
            (string Trigger, int At, int Len)? best = null;
            foreach (var trigger in concept.Triggers)
            {
                var t = TurkishText.Stems(trigger);
                var at = IndexOf(stems, t);
                if (at >= 0 && (best is null || t.Count > best.Value.Len)) best = (trigger, at, t.Count);
            }
            if (best is { } b) raw.Add((concept, b.Trigger, b.At, b.Len));
        }

        // "alıcı firma": "firma" tek başına satıcıyı çağırmasın.
        if (raw.Count(r => r.C.Scope) > 1)
            raw.RemoveAll(r => r.C.Scope && TurkishText.StemOf(TurkishText.Words(r.Trigger)[0]) is "firma" or "sirke");

        // Uzun ifade ("kdv oranı") kısa olanı ("kdv") kapsıyorsa kısa olanın ağırlığı düşer.
        return [.. raw.Select(r =>
        {
            var covered = raw.Any(o => o.Len > r.Len && o.At <= r.At && o.At + o.Len >= r.At + r.Len);
            return new ConceptHit(r.C, covered ? 0.3 : r.Len, r.Trigger);
        })];
    }

    internal static int IndexOf(IReadOnlyList<string> haystack, IReadOnlyList<string> needle)
    {
        if (needle.Count == 0) return -1;
        for (var i = 0; i + needle.Count <= haystack.Count; i++)
        {
            var ok = true;
            for (var j = 0; ok && j < needle.Count; j++) ok = haystack[i + j] == needle[j];
            if (ok) return i;
        }
        return -1;
    }

    [GeneratedRegex("""["“”«»](?<p>[^"“”«»\n]{2,120})["“”«»]|(?<![\p{L}\p{N}])['‘](?<p>[^'’\n]{2,120})['’](?![\p{L}])""")]
    private static partial Regex PhraseRe();

    // cbc:Note, $varX, InvoicedQuantity (iki büyük harfli tek sözcük), #despatchTable
    [GeneratedRegex(@"\$[\w.-]+|\b(?:cac|cbc|n1|ext|xsl):[\w.-]+|\b[A-Z][a-z]+(?:[A-Z][a-z]+)+(?:ID)?\b|(?<=[#.])[A-Za-z][\w-]{2,}")]
    private static partial Regex NameRe();

    [GeneratedRegex(@"(?<alt>\ben (?:alt|son)|\b(?:sayfa|fatura|irsaliye|sablon|belge)n?[iu]?n?\w{0,3} (?:alt|son)(?:in|un|i|u|a|da)|\bfooter\b|\balt ?bilgi|\bdip ?not)|(?<ust>\ben (?:ust|bas)|\b(?:sayfa|fatura|irsaliye|sablon|belge)n?[iu]?n?\w{0,3} (?:ust|bas)(?:in|un|i|u|a|da)|\bheader\b|\bust ?bilgi)")]
    private static partial Regex BottomTopRe();

    [GeneratedRegex(@"\b(?:bura|sura|secili|sectig|imlec)\w*|\b(?:bu|su) (?:satir|alan|kisim|kism|bolum|hucre|kolon|sutun|yazi|blok|kod)")]
    private static partial Regex CursorRe();

    [GeneratedRegex(@"\b(?:satir|l)\s*(?<a>[0-9]{1,6})\b|\b(?<b>[0-9]{1,6})\s*[.']?\s*(?:inci|nci|uncu|ncu)?\s*satir")]
    private static partial Regex LineRe();
}
