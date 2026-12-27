namespace XsltCraft.Application.Ai.Chat;

/// <summary>Bir model sağlayıcısına taşıma katmanı: mesajları gönderir, cevabı akıtır. Prompt ve bağlam burada kurulmaz.</summary>
public interface IAiAssistantProvider
{
    /// <summary>Ayar/bayrak adı: "gemini" ya da "ollama".</summary>
    string Name { get; }

    /// <summary>Kullanıcıya gösterilen ad.</summary>
    string DisplayName { get; }

    /// <summary>Çalışmak için gereken ayarlar (anahtar, model) tanımlı mı.</summary>
    bool IsConfigured { get; }

    /// <summary>Görsel girdiyi işleyebilir mi.</summary>
    bool SupportsVision { get; }

    bool Supports(AiModelTier tier);

    /// <summary>Son parçada <see cref="AiReplyPart.End"/> doludur. Hatalar <see cref="AiProviderException"/> olarak fırlar.</summary>
    IAsyncEnumerable<AiReplyPart> StreamAsync(IReadOnlyList<AiChatMessage> messages, AiModelTier tier, CancellationToken ct);
}

/// <summary>İsteğin gidebileceği sağlayıcılar, öncelik sırasıyla (yönetici tercihi + ayarlar). Boş liste = kullanılamıyor.</summary>
public interface IAiProviderRouter
{
    Task<IReadOnlyList<IAiAssistantProvider>> ResolveAsync(bool withImages, CancellationToken ct = default);
}
