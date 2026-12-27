using System.Net;
using System.Text.Json;

using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

using XsltCraft.Application.Ai;
using XsltCraft.Application.Ai.Chat;
using XsltCraft.Infrastructure.Ai;

namespace XsltCraft.Infrastructure.Tests.Ai;

/// <summary>Sağlayıcıya giden istek ve sağlayıcı hatasının kullanıcıya nasıl yansıdığı (gerçek ağ yok).</summary>
public class ProviderPayloadTests
{
    private const string Key = "gizli-anahtar";
    private static readonly AiImageInput Image = new("image/png", "iVBORw0KGgo=", 1536, 864, 8);

    private static List<AiChatMessage> Messages(bool withImage) =>
    [
        new(AiChatRole.System, "kurallar"),
        new(AiChatRole.User, "önceki soru"),
        new(AiChatRole.Assistant, "önceki cevap"),
        new(AiChatRole.User, "toplamları sağa hizala", withImage ? [Image] : null),
    ];

    private static JsonElement Json(object payload, JsonSerializerOptions options) => JsonDocument.Parse(JsonSerializer.Serialize(payload, options)).RootElement;

    // ── Gemini ───────────────────────────────────────────────────────────────

    private static JsonElement Gemini(bool withImage, AiModelTier tier = AiModelTier.Standard) =>
        Json(GeminiAssistantProvider.BuildPayload(Messages(withImage), tier, new GeminiOptions()), GeminiAssistantProvider.JsonOptions);

    [Fact]
    public void Gemini_WithImage_InlineDataBeforeText_InLastUserTurnOnly()
    {
        var root = Gemini(withImage: true);

        Assert.Equal("kurallar", root.GetProperty("system_instruction").GetProperty("parts")[0].GetProperty("text").GetString());
        var contents = root.GetProperty("contents").EnumerateArray().ToList();
        Assert.Equal(["user", "model", "user"], contents.Select(c => c.GetProperty("role").GetString()));

        var parts = contents[^1].GetProperty("parts").EnumerateArray().ToList();
        Assert.Equal(2, parts.Count);
        Assert.Equal(Image.Base64, parts[0].GetProperty("inline_data").GetProperty("data").GetString());
        Assert.False(parts[0].TryGetProperty("text", out _)); // "text":"" gönderilirse Gemini 400 döner
        Assert.Equal("toplamları sağa hizala", parts[1].GetProperty("text").GetString());
        Assert.DoesNotContain("inline_data", string.Concat(contents[..^1].Select(c => c.GetRawText())));
    }

    [Fact]
    public void Gemini_ThinkingLevel_OnlyForStrongModel()
    {
        Assert.False(Gemini(withImage: false).GetProperty("generationConfig").TryGetProperty("thinkingConfig", out _));
        Assert.Equal("LOW", Gemini(withImage: false, AiModelTier.Strong).GetProperty("generationConfig").GetProperty("thinkingConfig").GetProperty("thinkingLevel").GetString());
    }

    [Fact]
    public async Task Gemini_KeyGoesInHeader_ReplyAndUsageAreRead()
    {
        var http = new StubHttp(HttpStatusCode.OK, """
            data: {"candidates":[{"content":{"parts":[{"text":"düşünce","thought":true},{"text":"Mer"}]}}]}

            data: {"candidates":[{"content":{"parts":[{"text":"haba"}]},"finishReason":"STOP"}],"usageMetadata":{"promptTokenCount":10,"candidatesTokenCount":3,"thoughtsTokenCount":4}}

            """);

        var parts = await Read(GeminiProvider(http));

        Assert.Equal("Merhaba", string.Concat(parts.Select(p => p.Text)));
        Assert.Equal(new AiReplyEnd("gemini-3.5-flash-lite", false, 10, 7), parts[^1].End);
        Assert.DoesNotContain(Key, http.Url);
        Assert.Equal(Key, http.KeyHeader);
    }

    [Theory]
    [InlineData(HttpStatusCode.TooManyRequests, "gemini_rate_limited", false)]
    [InlineData(HttpStatusCode.Forbidden, "gemini_auth", true)]
    [InlineData(HttpStatusCode.InternalServerError, "gemini_http_error", false)]
    public async Task Gemini_HttpError_BecomesReadableError_WithoutRawBody(HttpStatusCode status, string code, bool providerDown)
    {
        var error = await Assert.ThrowsAsync<AiProviderException>(() => Read(GeminiProvider(new StubHttp(status, "iç ayrıntı"))));

        Assert.Equal((code, providerDown), (error.Code, error.ProviderDown));
        Assert.DoesNotContain("iç ayrıntı", error.Message);
    }

    [Fact]
    public async Task Gemini_StreamEndingEarly_IsAnError()
    {
        var http = new StubHttp(HttpStatusCode.OK, "data: {\"candidates\":[{\"content\":{\"parts\":[{\"text\":\"yarım\"}]}}]}\n\n");

        Assert.Equal("gemini_stalled", (await Assert.ThrowsAsync<AiProviderException>(() => Read(GeminiProvider(http)))).Code);
    }

    private static GeminiAssistantProvider GeminiProvider(StubHttp http) =>
        new(http, Options.Create(new AiOptions { Gemini = new GeminiOptions { ApiKey = Key } }), NullLogger<GeminiAssistantProvider>.Instance);

    // ── Ollama ───────────────────────────────────────────────────────────────

    private static readonly OllamaOptions OllamaCfg = new() { Model = "metin", VisionModel = "gorsel" };

    private static JsonElement Ollama(bool withImage) => Json(OllamaAssistantProvider.BuildPayload(Messages(withImage), OllamaCfg), OllamaAssistantProvider.JsonOptions);

    [Fact]
    public void Ollama_WithImage_UsesVisionModel_ImagesOnLastUserOnly()
    {
        var root = Ollama(withImage: true);

        Assert.Equal("gorsel", root.GetProperty("model").GetString());
        var messages = root.GetProperty("messages").EnumerateArray().ToList();
        Assert.Equal(["system", "user", "assistant", "user"], messages.Select(m => m.GetProperty("role").GetString()));
        Assert.Equal([Image.Base64], messages[^1].GetProperty("images").EnumerateArray().Select(e => e.GetString()));
        Assert.All(messages[..^1], m => Assert.False(m.TryGetProperty("images", out _)));
    }

    [Fact]
    public void Ollama_TextOnly_UsesTextModel_ThinkingOff()
    {
        var root = Ollama(withImage: false);

        Assert.Equal("metin", root.GetProperty("model").GetString());
        Assert.False(root.GetProperty("think").GetBoolean());
        Assert.Equal(OllamaCfg.NumCtx, root.GetProperty("options").GetProperty("num_ctx").GetInt32());
        Assert.DoesNotContain("\"images\"", root.GetRawText());
    }

    [Fact]
    public async Task Ollama_ReadsReply_AndReportsCutOff()
    {
        var http = new StubHttp(HttpStatusCode.OK, """
            {"message":{"role":"assistant","content":"Mer"},"done":false}
            {"message":{"role":"assistant","content":"haba"},"done":false}
            {"message":{"role":"assistant","content":""},"done":true,"done_reason":"length","prompt_eval_count":12,"eval_count":5}
            """);

        var parts = await Read(new OllamaAssistantProvider(http, Options.Create(new AiOptions { Ollama = OllamaCfg }), NullLogger<OllamaAssistantProvider>.Instance));

        Assert.Equal("Merhaba", string.Concat(parts.Select(p => p.Text)));
        Assert.Equal(new AiReplyEnd("metin", true, 12, 5), parts[^1].End);
    }

    private static async Task<List<AiReplyPart>> Read(IAiAssistantProvider provider)
    {
        var parts = new List<AiReplyPart>();
        await foreach (var part in provider.StreamAsync(Messages(withImage: false), AiModelTier.Standard, CancellationToken.None)) parts.Add(part);
        return parts;
    }

    private sealed class StubHttp(HttpStatusCode status, string body) : HttpMessageHandler, IHttpClientFactory
    {
        public string Url { get; private set; } = string.Empty;
        public string? KeyHeader { get; private set; }

        public HttpClient CreateClient(string name) => new(this, disposeHandler: false) { BaseAddress = new Uri("http://localhost:1") };

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Url = request.RequestUri!.ToString();
            KeyHeader = request.Headers.TryGetValues("x-goog-api-key", out var values) ? values.Single() : null;
            return Task.FromResult(new HttpResponseMessage(status) { Content = new StringContent(body) });
        }
    }
}
