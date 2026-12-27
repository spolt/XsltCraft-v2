using System.Text.RegularExpressions;

using XsltCraft.Application.Ai.Retrieval;

namespace XsltCraft.Application.Ai.Assistant;

/// <summary>İsteğin türü (yazılışından). Cevabın istekle çelişip çelişmediğini denetlemek içindir; akışı tek başına yönetmez.</summary>
internal sealed partial class RequestIntent(string question)
{
    private readonly string _folded = TurkishText.Fold(question);

    public bool WantsChange => ChangeRe().IsMatch(_folded) && !QuestionRe().IsMatch(_folded);
    public bool WantsFix => FixRe().IsMatch(_folded);
    /// <summary>Yer değiştirme; içinde silme de istenen karışık istekler sayılmaz.</summary>
    public bool WantsMove => MoveRe().IsMatch(_folded) && !RemoveRe().IsMatch(_folded);

    /// <summary>Tablonun başına taşıma: "ilk satır olsun", "en sola al". Sayfanın başı ("faturanın en üstüne") sayılmaz.</summary>
    public bool WantsFirst => IsToEdge && FirstRe().IsMatch(_folded) && !LastRe().IsMatch(_folded);
    /// <summary>Tablonun sonuna taşıma: "en sona taşı", "son kolon olsun".</summary>
    public bool WantsLast => IsToEdge && LastRe().IsMatch(_folded) && !FirstRe().IsMatch(_folded);
    /// <summary>"İlk satırın altına" bir uç değil, başka bir satırın yanıdır.</summary>
    private bool IsToEdge => WantsMove && ReferencePlace is null && !PageEdgeRe().IsMatch(_folded);

    /// <summary>İsteğin yer olarak gösterdiği şey: "Notlar kısmı toplamların üstüne gelsin" → "toplamlarin".</summary>
    public string? ReferencePlace
    {
        get
        {
            if (PlaceRe().Match(_folded) is not { Success: true } match) return null;
            var words = match.Groups[1].Value.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            // Önündeki "…satırını", "…kısmı" taşınan şeydir; yer ondan sonra başlar.
            var place = words[(Array.FindLastIndex(words[..^1], w => w[^1] is 'i' or 'u') + 1)..];
            return string.Join(' ', place is [var only] && GenericRe().IsMatch(only) ? words : place);
        }
    }

    [GeneratedRegex(@"((?:\S+ ){0,2}\S+(?:[iu]n|[dt][ae]n)) (?:ust|alt|once|sonra|yan|sag|sol|arka|onu)\w*")]
    private static partial Regex PlaceRe();

    [GeneratedRegex(@"^(?:satir|kolon|sutun|kism|bolum|yazi|alan|tablo|kutu)")]
    private static partial Regex GenericRe();

    [GeneratedRegex(@"\b(?:degistir|yap|olsun|olmasin|yaz(?:sin|alim|masin)\b|ekle|kaldir|sil\b|silin|gizle|gosterme|gorunmesin|gorunsun|cikar|tasi\b|tasiyal|buyut|kucult|genislet|daralt|kalin|hizala|ortala|yasla|duzelt|degissin|gelsin)")]
    private static partial Regex ChangeRe();

    [GeneratedRegex(@"\b(?:neden|niye|nicin|nereden|nerede|nereye|hangi|nasil|nedir|ne ise|kac)\b")]
    private static partial Regex QuestionRe();

    [GeneratedRegex(@"\b(?:hata|derlen|duzelt|bozuk|bozul|calismiyor|acilmiyor)")]
    private static partial Regex FixRe();

    [GeneratedRegex(@"\b(?:yer\w* degis|tasi(?!yici)|(?:once|sonra|basa|sona|ust\w*|alt\w*|sag\w*|sol\w*|ilk \w+|son \w+) (?:al\b|alalim|gelsin|olsun|yazsin|koy\b))")]
    private static partial Regex MoveRe();

    [GeneratedRegex(@"\b(?:en (?:bas|ust|sol)(?!\w*[dt][ae]n\b)|ilk (?:satir|sira|kolon|sutun)|basa\b)")]
    private static partial Regex FirstRe();

    [GeneratedRegex(@"\b(?:en (?:son|alt|sag)(?!\w*[dt][ae]n\b)|son (?:satir|sira|kolon|sutun)|sona\b)")]
    private static partial Regex LastRe();

    [GeneratedRegex(@"\b(?:fatura|irsaliye|sayfa|belge|sablon)n?[iu]n (?:en )?(?:bas|ust|alt|son)")]
    private static partial Regex PageEdgeRe();

    [GeneratedRegex(@"\b(?:kaldir|sil\b|silin|gizle|cikar|gosterme|gorunmesin)")]
    private static partial Regex RemoveRe();
}
