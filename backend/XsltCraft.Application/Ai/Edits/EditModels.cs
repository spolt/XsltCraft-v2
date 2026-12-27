using System.Text;

namespace XsltCraft.Application.Ai.Edits;

internal enum EditKind { Replace, ReplaceAll, Delete, Insert, Move }

/// <param name="Search">Replace: aranan satırlar. Delete ve Move: elemanın açılış satırı (doğrulama için).</param>
/// <param name="LineHint">Bloğun başlığındaki satır numarası; aynı metin birden çok yerdeyse en yakını seçilir.</param>
/// <param name="NoDivider">Değiştirme bloğunda "=======" yok; yeni metin bilinmediği için silme sayılmaz.</param>
/// <param name="Unclosed">Kapanış satırı yazılmamış ve içeriğin nerede bittiği belirsiz; açıklama cümlesi şablona karışabilir.</param>
/// <param name="Target">Move: elemanın taşınacağı satır.</param>
/// <param name="AfterTarget">Hedef satırın önüne değil arkasına.</param>
internal sealed record EditBlock(EditKind Kind, string Search, string Replace, int? LineHint, bool NoDivider = false, int? Target = null, bool AfterTarget = false, bool Unclosed = false);

/// <param name="Text">Blokların çıkarıldığı, kullanıcıya gösterilecek açıklama.</param>
/// <param name="NeededRanges">Modelin görmek istediği satır aralıkları ("NEED: 100-180").</param>
/// <param name="Truncated">Cevap bir bloğun ortasında bitti.</param>
internal sealed record ParsedReply(string Text, IReadOnlyList<EditBlock> Edits, IReadOnlyList<(int From, int To)> NeededRanges, bool Truncated);

/// <summary>Özgün belgedeki [Start, End) aralığının yerine geçecek metin.</summary>
/// <param name="Moved">Buradaki eleman silinmedi, başka yere taşındı.</param>
internal sealed record ResolvedEdit(int Start, int End, int StartLine, int EndLine, string OldText, string NewText, bool Moved = false);

/// <param name="Reason">Modele geri bildirim olarak yazılır (İngilizce).</param>
internal sealed record EditFailure(EditBlock Block, string Reason, int? NearLine);

/// <summary>Uygulanabilen ama büyük olasılıkla istenen sonucu vermeyen düzenleme.</summary>
/// <param name="ForModel">Modele geri bildirim (İngilizce).</param>
/// <param name="ForUser">Model ısrar ederse kullanıcıya gösterilen uyarı.</param>
internal sealed record EditCaution(string ForModel, string ForUser);

internal sealed record EditPlan(IReadOnlyList<ResolvedEdit> Edits, IReadOnlyList<EditFailure> Failures, IReadOnlyList<EditCaution> Cautions)
{
    public string ApplyTo(string source)
    {
        var sb = new StringBuilder(source.Length + 256);
        var cursor = 0;
        foreach (var e in Edits)
        {
            sb.Append(source, cursor, e.Start - cursor).Append(e.NewText);
            cursor = e.End;
        }
        return sb.Append(source, cursor, source.Length - cursor).ToString();
    }
}
