namespace XsltCraft.Application.Ai;

public class AiOptions
{
    public const string SectionName = "Ai";

    public bool Enabled { get; set; }
    public OllamaOptions Ollama { get; set; } = new();
    public GeminiOptions Gemini { get; set; } = new();
    /// <summary>0 = sınırsız. Yaklaşık token hesabı: kullanıcıya giden karakter sayısı / 4.</summary>
    public int DailyTokenBudgetPerUser { get; set; } = 50_000;
    /// <summary>
    /// "auto" | "ollama" | "gemini". DB FeatureFlag (ai.preferred_provider) öncelikli. "auto" ve "gemini": Gemini önce,
    /// yerel model yedek; "ollama": yerel model önce, Gemini yedek.
    /// </summary>
    public string PreferredProvider { get; set; } = "auto";

    public VisionOptions Vision { get; set; } = new();
}

/// <summary>
/// Sohbete ekran görüntüsü (vision) desteği. Görseller geçicidir: DB/storage'a yazılmaz, loglanmaz.
/// Plan bazlı mesaj başına limit Membership'te (MaxAiImagesPerMessage); buradaki değerler teknik tavandır.
/// </summary>
public class VisionOptions
{
    /// <summary>Varsayılan kapalı. DB FeatureFlag (ai.vision_enabled) öncelikli.</summary>
    public bool Enabled { get; set; }
    /// <summary>Tercih "ollama" iken yerel vision modeli yoksa/çökerse Gemini'ye izin verilsin mi. DB FeatureFlag (ai.vision_gemini_fallback) öncelikli.</summary>
    public bool GeminiFallback { get; set; } = true;
    /// <summary>Mesaj başına teknik tavan (plan limiti bunu aşamaz).</summary>
    public int MaxImagesPerMessage { get; set; } = 3;
    /// <summary>Decode edilmiş görsel başına üst sınır (bayt).</summary>
    public int MaxImageBytes { get; set; } = 1_572_864;
    /// <summary>Mesajdaki tüm görsellerin decode edilmiş toplamı (bayt).</summary>
    public int MaxTotalBytes { get; set; } = 4_194_304;
    /// <summary>Uzun kenar üst sınırı (piksel). İstemci 1536'ya küçültür; bu sunucu tavanı.</summary>
    public int MaxLongEdgePx { get; set; } = 2048;
    /// <summary>Toplam piksel üst sınırı (decompression bomb koruması).</summary>
    public int MaxPixels { get; set; } = 4_200_000;
    /// <summary>Kotaya görsel başına eklenen yaklaşık token (girdi maliyeti). Yalnız çıktı üretildiyse eklenir.</summary>
    public int TokenCostPerImage { get; set; } = 1000;
    /// <summary>Kullanıcı başına dakikada görselli istek sınırı.</summary>
    public int PerUserPerMinute { get; set; } = 10;
}

/// <summary>Yerel model. Bir soru ~5–9 bin token bağlam taşır: ekran kartı olmayan sunucuda cevap dakikalar sürer.</summary>
public class OllamaOptions
{
    public string BaseUrl { get; set; } = "http://localhost:11434";
    /// <summary>Ollama ≥ 0.40 ve ~8 GB ekran belleği ister.</summary>
    public string Model { get; set; } = "qwen3.5:9b";
    /// <summary>Görselli mesajların modeli; boş = yerelde görsel desteklenmez. <see cref="Model"/> ile aynı olabilir.</summary>
    public string VisionModel { get; set; } = string.Empty;
    /// <summary>Sunucuya TCP bağlantısı için süre.</summary>
    public int ConnectTimeoutSeconds { get; set; } = 3;
    /// <summary>
    /// İlk token'a kadar süre. Ollama yanıt başlıklarını da ilk token'la gönderir; model yükleme ve uzun bağlamın
    /// okunması bu süreye dahildir.
    /// </summary>
    public int FirstTokenTimeoutSeconds { get; set; } = 180;
    public int MaxTokens { get; set; } = 4096;
    /// <summary>Bağlam penceresi (token): soru + geçmiş + düzeltme turları + cevap. Değişirse model yeniden yüklenir.</summary>
    public int NumCtx { get; set; } = 16_384;
    /// <summary>Modelin bellekte tutulma süresi ("5m", "30m", "-1" = sınırsız).</summary>
    public string KeepAlive { get; set; } = "30m";
}

public class GeminiOptions
{
    public bool Enabled { get; set; }
    public string ApiKey { get; set; } = string.Empty;
    /// <summary>Her soruda kullanılan hızlı model.</summary>
    public string Model { get; set; } = "gemini-3.5-flash-lite";
    /// <summary>Cevap denetimden geçmezse ya da kullanıcı beğenmezse denenen güçlü model; boş = yalnız <see cref="Model"/>.</summary>
    public string StrongModel { get; set; } = "gemini-helium";
    /// <summary>Güçlü modelin düşünme düzeyi (LOW | MEDIUM | HIGH); boş = modelin varsayılanı.</summary>
    public string StrongThinkingLevel { get; set; } = "LOW";
    /// <summary>Düşünme + cevap için üst sınır (token).</summary>
    public int MaxTokens { get; set; } = 8192;
    public int ConnectTimeoutSeconds { get; set; } = 5;
    public int FirstTokenTimeoutSeconds { get; set; } = 30;
}
