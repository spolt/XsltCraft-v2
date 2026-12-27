using System.Net;
using System.Net.Http.Json;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.Json.Serialization;

using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

using XsltCraft.Application.Ai;
using XsltCraft.Application.Ai.Chat;

namespace XsltCraft.Infrastructure.Ai;

/// <summary>
/// Yerel model (Ollama <c>/api/chat</c>, NDJSON). Ollama yanıt başlıklarını ilk token'la birlikte gönderir; bu yüzden
/// bağlantı süresi TCP'ye (<c>SocketsHttpHandler.ConnectTimeout</c>), ilk token süresi başlık + ilk satıra uygulanır.
/// </summary>
public class OllamaAssistantProvider(IHttpClientFactory httpClientFactory, IOptions<AiOptions> options, ILogger<OllamaAssistantProvider> logger)
    : IAiAssistantProvider
{
    private readonly OllamaOptions _options = options.Value.Ollama;

    internal static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    public string Name => "ollama";
    public string DisplayName => "Yerel model";
    public bool IsConfigured => !string.IsNullOrWhiteSpace(_options.BaseUrl) && !string.IsNullOrWhiteSpace(_options.Model);
    public bool SupportsVision => IsConfigured && !string.IsNullOrWhiteSpace(_options.VisionModel);
    public bool Supports(AiModelTier tier) => tier == AiModelTier.Standard;

    public async IAsyncEnumerable<AiReplyPart> StreamAsync(
        IReadOnlyList<AiChatMessage> messages, AiModelTier tier, [EnumeratorCancellation] CancellationToken ct)
    {
        var payload = BuildPayload(messages, _options);
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/chat") { Content = JsonContent.Create(payload, options: JsonOptions) };
        var source = new AiReplySource(Name, DisplayName, TimeSpan.FromSeconds(_options.FirstTokenTimeoutSeconds), (status, body) => Describe(status, body, payload.Model));

        var any = false;
        await foreach (var line in AiReplyLines.ReadAsync(httpClientFactory.CreateClient("ollama"), request, source, logger, ct))
        {
            if (Parse(line) is not { } chunk) continue;
            if (chunk.Error is { Length: > 0 } error)
            {
                logger.LogWarning("Ollama akış hatası: {Error}", error.Length <= 500 ? error : error[..500]);
                throw new AiProviderException("ollama_error", "Yerel model cevap üretemedi.");
            }
            if (chunk.Message?.Content is { Length: > 0 } text)
            {
                any = true;
                yield return new AiReplyPart(text);
            }
            if (!chunk.Done) continue;
            yield return new AiReplyPart(string.Empty, new AiReplyEnd(payload.Model, chunk.DoneReason == "length", chunk.PromptEvalCount, chunk.EvalCount));
            yield break;
        }
        throw new AiProviderException("ollama_stalled", any ? "Yerel model cevabı yarıda kesildi." : "Yerel model boş cevap verdi.", transient: true);
    }

    private OllamaChunk? Parse(string line)
    {
        try
        {
            return JsonSerializer.Deserialize<OllamaChunk>(line, JsonOptions);
        }
        catch (JsonException ex)
        {
            logger.LogWarning(ex, "Ollama satırı okunamadı.");
            return null;
        }
    }

    private static AiProviderException Describe(HttpStatusCode status, string body, string model) =>
        status == HttpStatusCode.NotFound || body.Contains("not found", StringComparison.OrdinalIgnoreCase)
            ? new("ollama_model_not_found", $"Yerel model yüklü değil ({model}).")
            : new("ollama_http_error", "Yerel model şu an cevap veremiyor.");

    /// <summary>İstek gövdesini kurar (saf; ağ yok) — payload testleri için ayrı.</summary>
    internal static OllamaChatRequest BuildPayload(IReadOnlyList<AiChatMessage> messages, OllamaOptions options) => new()
    {
        Model = messages.Any(m => m.Images is { Count: > 0 }) ? options.VisionModel : options.Model,
        Stream = true,
        // Düşünme kapalı: yerelde dakikalar sürüyor, düzenleme bloklarının doğruluğunu artırmıyor.
        Think = false,
        KeepAlive = options.KeepAlive,
        Messages =
        [
            .. messages.Select(m => new OllamaMessage
            {
                Role = m.Role switch { AiChatRole.System => "system", AiChatRole.Assistant => "assistant", _ => "user" },
                Content = m.Content,
                Images = m.Images is { Count: > 0 } images ? [.. images.Select(i => i.Base64)] : null,
            }),
        ],
        Options = new OllamaChatOptions { NumPredict = options.MaxTokens, NumCtx = options.NumCtx, Temperature = 0.1 },
    };

    internal sealed class OllamaChatRequest
    {
        public string Model { get; set; } = string.Empty;
        public bool Stream { get; set; }
        public bool Think { get; set; }
        public string? KeepAlive { get; set; }
        public List<OllamaMessage> Messages { get; set; } = [];
        public OllamaChatOptions? Options { get; set; }
    }

    internal sealed class OllamaMessage
    {
        public string Role { get; set; } = string.Empty;
        public string Content { get; set; } = string.Empty;
        /// <summary>Base64 görseller (data: öneki yok).</summary>
        public List<string>? Images { get; set; }
    }

    internal sealed class OllamaChatOptions
    {
        public int NumPredict { get; set; }
        public int NumCtx { get; set; }
        public double Temperature { get; set; }
    }

    private sealed class OllamaChunk
    {
        public OllamaMessage? Message { get; set; }
        public bool Done { get; set; }
        public string? DoneReason { get; set; }
        public string? Error { get; set; }
        public int PromptEvalCount { get; set; }
        public int EvalCount { get; set; }
    }
}
