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

/// <summary>Google Generative Language API (Gemini) — streamGenerateContent SSE. Yalnız Ai:Gemini:Enabled=true ise kayıtlıdır.</summary>
public class GeminiAssistantProvider(IHttpClientFactory httpClientFactory, IOptions<AiOptions> options, ILogger<GeminiAssistantProvider> logger)
    : IAiAssistantProvider
{
    private const string BaseEndpoint = "https://generativelanguage.googleapis.com/v1beta/models";

    private readonly GeminiOptions _options = options.Value.Gemini;

    internal static readonly JsonSerializerOptions JsonOptions = new() { DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull };

    public string Name => "gemini";
    public string DisplayName => "Gemini";
    public bool IsConfigured => !string.IsNullOrWhiteSpace(_options.ApiKey) && !string.IsNullOrWhiteSpace(_options.Model);
    public bool SupportsVision => IsConfigured;
    public bool Supports(AiModelTier tier) => tier == AiModelTier.Standard || !string.IsNullOrWhiteSpace(_options.StrongModel);

    public async IAsyncEnumerable<AiReplyPart> StreamAsync(
        IReadOnlyList<AiChatMessage> messages, AiModelTier tier, [EnumeratorCancellation] CancellationToken ct)
    {
        var model = tier == AiModelTier.Strong ? _options.StrongModel : _options.Model;
        using var request = new HttpRequestMessage(HttpMethod.Post, $"{BaseEndpoint}/{Uri.EscapeDataString(model)}:streamGenerateContent?alt=sse")
        {
            Content = JsonContent.Create(BuildPayload(messages, tier, _options), options: JsonOptions),
        };
        request.Headers.Add("x-goog-api-key", _options.ApiKey);

        var source = new AiReplySource(Name, DisplayName, TimeSpan.FromSeconds(_options.FirstTokenTimeoutSeconds), (status, _) => Describe(status, model));
        var any = false;
        Usage? usage = null;
        await foreach (var line in AiReplyLines.ReadAsync(httpClientFactory.CreateClient("gemini"), request, source, logger, ct))
        {
            if (Parse(line) is not { } chunk) continue;
            usage = chunk.UsageMetadata ?? usage;
            if (chunk.PromptFeedback?.BlockReason is { Length: > 0 } reason) throw Blocked(reason);
            if (chunk.Candidates is not [{ } candidate, ..]) continue;

            var text = string.Concat(candidate.Content?.Parts.Where(p => p.Thought != true).Select(p => p.Text) ?? []);
            if (text.Length > 0)
            {
                any = true;
                yield return new AiReplyPart(text);
            }
            if (string.IsNullOrEmpty(candidate.FinishReason)) continue;
            if (!any && candidate.FinishReason is not ("STOP" or "MAX_TOKENS")) throw Blocked(candidate.FinishReason);
            // Metin başladıktan sonra gelen SAFETY, RECITATION gibi nedenler de cevabı yarıda keser.
            yield return new AiReplyPart(string.Empty, new AiReplyEnd(model, candidate.FinishReason != "STOP",
                usage?.PromptTokenCount ?? 0, (usage?.CandidatesTokenCount ?? 0) + (usage?.ThoughtsTokenCount ?? 0)));
            yield break;
        }
        throw new AiProviderException("gemini_stalled", any ? "Gemini cevabı yarıda kesildi." : "Gemini boş cevap verdi.", transient: true);
    }

    private GeminiChunk? Parse(string line)
    {
        if (!line.StartsWith("data:", StringComparison.Ordinal)) return null;
        try
        {
            return JsonSerializer.Deserialize<GeminiChunk>(line.AsSpan(5));
        }
        catch (JsonException ex)
        {
            logger.LogWarning(ex, "Gemini SSE satırı okunamadı.");
            return null;
        }
    }

    private AiProviderException Blocked(string reason)
    {
        logger.LogWarning("Gemini cevap üretmedi: {Reason}", reason);
        return new AiProviderException("gemini_blocked", "Gemini bu isteği cevaplamadı.");
    }

    private static AiProviderException Describe(HttpStatusCode status, string model) => status switch
    {
        HttpStatusCode.TooManyRequests => new("gemini_rate_limited", "Gemini kullanım sınırı doldu."),
        HttpStatusCode.NotFound => new("gemini_model_not_found", $"Gemini modeli bulunamadı ({model})."),
        HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden => new("gemini_auth", "Gemini anahtarı kabul edilmedi.", providerDown: true),
        HttpStatusCode.BadRequest => new("gemini_bad_request", "Gemini isteği kabul etmedi."),
        _ => new("gemini_http_error", "Gemini şu an cevap veremiyor.", transient: status >= HttpStatusCode.InternalServerError),
    };

    /// <summary>İstek gövdesini kurar (saf; ağ yok) — payload testleri için ayrı.</summary>
    internal static GeminiRequest BuildPayload(IReadOnlyList<AiChatMessage> messages, AiModelTier tier, GeminiOptions options) => new()
    {
        SystemInstruction = messages.FirstOrDefault(m => m.Role == AiChatRole.System) is { } system
            ? new GeminiContent { Parts = [new GeminiPart { Text = system.Content }] }
            : null,
        Contents =
        [
            .. messages.Where(m => m.Role != AiChatRole.System).Select(m => new GeminiContent
            {
                Role = m.Role == AiChatRole.Assistant ? "model" : "user",
                // Görseller metinden önce gelir (Gemini önerisi); görsel parçasında "text" alanı olmaz.
                Parts =
                [
                    .. (m.Images ?? []).Select(i => new GeminiPart { InlineData = new GeminiInlineData { MimeType = i.MimeType, Data = i.Base64 } }),
                    new GeminiPart { Text = m.Content },
                ],
            }),
        ],
        GenerationConfig = new GeminiGenerationConfig
        {
            MaxOutputTokens = options.MaxTokens,
            ThinkingConfig = tier == AiModelTier.Strong && !string.IsNullOrWhiteSpace(options.StrongThinkingLevel)
                ? new GeminiThinkingConfig { ThinkingLevel = options.StrongThinkingLevel }
                : null,
        },
    };

    internal sealed class GeminiRequest
    {
        [JsonPropertyName("system_instruction")] public GeminiContent? SystemInstruction { get; set; }
        [JsonPropertyName("contents")] public List<GeminiContent> Contents { get; set; } = [];
        [JsonPropertyName("generationConfig")] public GeminiGenerationConfig? GenerationConfig { get; set; }
    }

    internal sealed class GeminiContent
    {
        [JsonPropertyName("role")] public string? Role { get; set; }
        [JsonPropertyName("parts")] public List<GeminiPart> Parts { get; set; } = [];
    }

    internal sealed class GeminiPart
    {
        [JsonPropertyName("text")] public string? Text { get; set; }
        [JsonPropertyName("thought")] public bool? Thought { get; set; }
        [JsonPropertyName("inline_data")] public GeminiInlineData? InlineData { get; set; }
    }

    internal sealed class GeminiInlineData
    {
        [JsonPropertyName("mime_type")] public string MimeType { get; set; } = string.Empty;
        [JsonPropertyName("data")] public string Data { get; set; } = string.Empty;
    }

    internal sealed class GeminiGenerationConfig
    {
        [JsonPropertyName("maxOutputTokens")] public int MaxOutputTokens { get; set; }
        [JsonPropertyName("thinkingConfig")] public GeminiThinkingConfig? ThinkingConfig { get; set; }
    }

    internal sealed class GeminiThinkingConfig
    {
        [JsonPropertyName("thinkingLevel")] public string ThinkingLevel { get; set; } = string.Empty;
    }

    private sealed class GeminiChunk
    {
        [JsonPropertyName("candidates")] public List<GeminiCandidate>? Candidates { get; set; }
        [JsonPropertyName("promptFeedback")] public GeminiPromptFeedback? PromptFeedback { get; set; }
        [JsonPropertyName("usageMetadata")] public Usage? UsageMetadata { get; set; }
    }

    private sealed class GeminiCandidate
    {
        [JsonPropertyName("content")] public GeminiContent? Content { get; set; }
        [JsonPropertyName("finishReason")] public string? FinishReason { get; set; }
    }

    private sealed class GeminiPromptFeedback
    {
        [JsonPropertyName("blockReason")] public string? BlockReason { get; set; }
    }

    private sealed class Usage
    {
        [JsonPropertyName("promptTokenCount")] public int PromptTokenCount { get; set; }
        [JsonPropertyName("candidatesTokenCount")] public int CandidatesTokenCount { get; set; }
        [JsonPropertyName("thoughtsTokenCount")] public int ThoughtsTokenCount { get; set; }
    }
}
