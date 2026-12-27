using System.Text;
using System.Text.RegularExpressions;

namespace XsltCraft.Application.Ai.Retrieval;

/// <summary>
/// Kullanıcının fatura verisini modele göndermeden önce maskeler: ad, VKN, tutar, adres dışarı çıkmaz. Kod, oran ve
/// biçim (tarih, sayı) anlam taşıdığı için korunur; model alanın var olduğunu ve neye benzediğini görür, değerini görmez.
/// </summary>
internal static partial class XmlMask
{
    private const int MaxCodeChars = 40;

    /// <summary>Değerleri kod listesinden gelen öznitelikler; seçim koşullarında kullanılır.</summary>
    public static readonly string[] CodeAttributes = ["schemeID", "unitCode", "currencyID"];

    /// <param name="element">Yerel eleman adı (ön ekli de olabilir).</param>
    public static string Value(string element, string value)
    {
        var v = value.Trim();
        if (v.Length == 0) return string.Empty;
        if (CodeElementRe().IsMatch(element) && v.Length <= MaxCodeChars) return v;
        if (DateRe().IsMatch(v)) return "2026-01-31";
        if (TimeRe().IsMatch(v)) return "10:30:00";
        if (NumberRe().IsMatch(v)) return DigitRe().Replace(v, "9");
        // "KRI: 12" gibi not önekleri şablonun koşullarında aranır.
        var prefix = element.EndsWith("Note", StringComparison.Ordinal) ? NotePrefixRe().Match(v).Value : string.Empty;
        return v.Length <= 3 ? "***" : $"{prefix}metin({v.Length - prefix.Length} kr)";
    }

    /// <summary>
    /// Kullanıcının XML'de seçtiği parça. Seçim bir etiketin ortasından başlayabildiği için ayrıştırılmaz:
    /// etiketler kalır, aralarındaki metin ve kod olmayan öznitelik değerleri maskelenir.
    /// </summary>
    public static string Fragment(string fragment, int maxChars)
    {
        var sb = new StringBuilder();
        var element = string.Empty;
        var at = 0;
        while (at < fragment.Length && sb.Length < maxChars)
        {
            var lt = fragment.IndexOf('<', at);
            var text = fragment[at..(lt < 0 ? fragment.Length : lt)];
            // İlk '<' öncesinde '>' varsa seçim etiketin içinden başlamıştır; o yarım etiket atılır.
            if (at == 0 && text.LastIndexOf('>') is >= 0 and var gt) text = text[(gt + 1)..];
            sb.Append(string.IsNullOrWhiteSpace(text) ? text : Value(element, text));
            if (lt < 0) break;
            // Yorum ve yönergede serbest metin vardır, atılır; CDATA elemanın değeridir, maskelenir.
            if (fragment.AsSpan(lt).StartsWith("<!") || fragment.AsSpan(lt).StartsWith("<?"))
            {
                var (open, close) = fragment.AsSpan(lt).StartsWith("<![CDATA[") ? ("<![CDATA[", "]]>")
                    : fragment.AsSpan(lt).StartsWith("<!--") ? ("<!--", "-->")
                    : fragment[lt + 1] == '?' ? ("<?", "?>") : ("<!", ">");
                var stop = fragment.IndexOf(close, lt + open.Length, StringComparison.Ordinal);
                if (open == "<![CDATA[") sb.Append(Value(element, fragment[(lt + open.Length)..(stop < 0 ? fragment.Length : stop)]));
                if (stop < 0) break;
                at = stop + close.Length;
                continue;
            }
            var end = TagEnd(fragment, lt);
            if (end < 0) break;
            var tag = fragment[lt..(end + 1)];
            element = TagNameRe().Match(tag).Value;
            sb.Append(AttributeRe().Replace(tag, KeepCode));
            at = end + 1;
        }
        return sb.Length <= maxChars ? sb.ToString() : sb.ToString(0, maxChars) + "…";
    }

    /// <summary>Etiketi kapatan '>'; tırnak içindeki '>' değerin parçasıdır.</summary>
    private static int TagEnd(string s, int from)
    {
        var quote = '\0';
        for (var i = from; i < s.Length; i++)
        {
            if (quote != '\0') { if (s[i] == quote) quote = '\0'; }
            else if (s[i] is '"' or '\'') quote = s[i];
            else if (s[i] == '>') return i;
        }
        return -1;
    }

    private static string KeepCode(Match m) => CodeAttributes.Contains(m.Groups["n"].Value) ? m.Value : m.Groups["n"].Value + "=\"…\"";

    [GeneratedRegex("(?:TypeCode|ProfileID|CustomizationID|UBLVersionID|CurrencyCode|Percent|MultiplierFactorNumeric|ChargeIndicator|CopyIndicator|LineCountNumeric|MeansCode|ReasonCode)$")]
    private static partial Regex CodeElementRe();

    [GeneratedRegex(@"^\d{4}-\d{2}-\d{2}")]
    private static partial Regex DateRe();

    [GeneratedRegex(@"^\d{2}:\d{2}")]
    private static partial Regex TimeRe();

    [GeneratedRegex(@"^-?\d+(?:[.,]\d+)*$")]
    private static partial Regex NumberRe();

    [GeneratedRegex(@"\d")]
    private static partial Regex DigitRe();

    [GeneratedRegex(@"^[A-Z]{2,4}:")]
    private static partial Regex NotePrefixRe();

    [GeneratedRegex(@"(?<=^</?)[\w:.-]+")]
    private static partial Regex TagNameRe();

    [GeneratedRegex("""(?<![\w:.-])(?<n>[\w:.-]+)\s*=\s*(?:"[^"]*"|'[^']*')""")]
    private static partial Regex AttributeRe();
}
