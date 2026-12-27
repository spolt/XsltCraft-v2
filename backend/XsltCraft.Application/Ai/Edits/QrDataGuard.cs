using XsltCraft.Application.Ai.Source;

namespace XsltCraft.Application.Ai.Edits;

/// <summary>
/// Karekodun gizli verisini korur. Veri görünen alanların adlarını tekrarladığı için "ETTN satırını kaldır" gibi bir
/// istekte model onu da silebilir; sonuç derlenir ama faturanın karekodu bozulur.
/// </summary>
internal sealed class QrDataGuard(XsltNodeIndex index)
{
    public static readonly EditCaution Loss = new(
        "These edits also remove the hidden QR code data (the element with id qrvalue). The invoice must keep it; leave that element in place.",
        "Bu değişiklik karekodun verisini de siliyor; uygularsanız faturadaki karekod çalışmaz.");

    /// <summary>Yalnız karekod verisine dokunan düzenlemeler çıkarılmış plan; taşıma iki parçalı olduğu için bölünmez.</summary>
    public EditPlan Keep(EditPlan plan)
    {
        var kept = plan.Edits.Where(e => e.Moved || !index.QrData.Any(qr => IsWithin(e, qr))).ToList();
        return kept.Count == plan.Edits.Count ? plan : plan with { Edits = kept };
    }

    /// <summary>Kalan düzenlemelerden biri veriyi daha büyük bir bölümle birlikte siliyor ya da bölüyor mu?</summary>
    public bool IsLostIn(IReadOnlyList<ResolvedEdit> edits) => index.QrData.Any(qr => edits.Any(e =>
        e.Start < qr.End && e.End > qr.Start && !(e.Start <= qr.Start && qr.End <= e.End && (e.Moved || e.NewText.Contains(XsltNodeIndex.QrDataId, StringComparison.OrdinalIgnoreCase)))));

    private bool IsWithin(ResolvedEdit edit, XsltNode qr)
    {
        var (start, end) = (edit.Start, edit.End);
        if (start == end) return qr.Start < start && start < qr.End;
        while (start < end && char.IsWhiteSpace(index.Source[start])) start++;
        while (end > start && char.IsWhiteSpace(index.Source[end - 1])) end--;
        return start < end && qr.Start <= start && end <= qr.End;
    }
}
