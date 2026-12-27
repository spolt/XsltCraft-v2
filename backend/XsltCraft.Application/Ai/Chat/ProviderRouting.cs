namespace XsltCraft.Application.Ai.Chat;

/// <summary>Yönetici tercihinden sağlayıcı sırası (saf, test edilebilir).</summary>
public static class ProviderRouting
{
    /// <summary>"ollama": yerel model önce, Gemini yedek. "auto", "gemini" ve bilinmeyen değer: Gemini önce, yerel model yedek.</summary>
    public static IReadOnlyList<string> Order(string? preferred) => preferred == "ollama" ? ["ollama", "gemini"] : ["gemini", "ollama"];

    /// <summary>
    /// Görselli istekte yalnız görsel işleyebilen sağlayıcılar. "ollama" katı tercihtir: görsel Gemini'ye ancak
    /// <paramref name="geminiFallback"/> açıksa gider. Boş liste = ekran görüntüsü kullanılamıyor.
    /// </summary>
    public static IReadOnlyList<string> ResolveVision(string? preferred, bool ollamaVision, bool geminiVision, bool geminiFallback) =>
    [
        .. Order(preferred)
            .Where(name => name == "ollama" ? ollamaVision : geminiVision)
            .Where(name => preferred != "ollama" || name == "ollama" || geminiFallback),
    ];
}
