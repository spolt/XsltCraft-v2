namespace XsltCraft.Application.Ai.Chat;

/// <summary>Standart model her soruda kullanılır; güçlü model zor kalan ya da beğenilmeyen cevapta denenir.</summary>
public enum AiModelTier { Standard, Strong }

public enum AiChatRole { System, User, Assistant }

public sealed record AiChatMessage(AiChatRole Role, string Content, IReadOnlyList<AiImageInput>? Images = null);

/// <param name="Text">Akıştaki yeni metin; son parçada boş olabilir.</param>
/// <param name="End">Yalnız son parçada dolu.</param>
public sealed record AiReplyPart(string Text, AiReplyEnd? End = null);

/// <param name="Truncated">Cevap çıktı sınırına takılıp yarım kaldı.</param>
public sealed record AiReplyEnd(string Model, bool Truncated, int InputTokens, int OutputTokens);

/// <summary>
/// Sağlayıcı cevap veremedi. <see cref="Exception.Message"/> kullanıcıya gösterilir (Türkçe, sağlayıcının ham
/// hata gövdesi olmadan); ham ayrıntı sağlayıcının günlüğündedir.
/// </summary>
/// <param name="providerDown">Hata modele özgü değil (bağlantı, anahtar): aynı sağlayıcının diğer modeli de denenmez.</param>
/// <param name="transient">Aynı istek hemen yeniden denenirse geçebilir (sunucu hatası, yarıda kesilen cevap).</param>
public sealed class AiProviderException(string code, string message, bool providerDown = false, bool transient = false, Exception? inner = null)
    : Exception(message, inner)
{
    public string Code { get; } = code;
    public bool ProviderDown { get; } = providerDown;
    public bool Transient { get; } = transient;
}
