using System.Diagnostics;
using System.Net.Http.Json;
using System.Text.Json.Serialization;

using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

using XsltCraft.Application.Ai;

namespace XsltCraft.Infrastructure.Ai;

public interface IAiProviderHealthService
{
    Task<IReadOnlyList<AiProviderHealth>> CheckAsync(CancellationToken ct = default);
}

public record AiProviderHealth(
    string Name,
    bool Configured,
    bool Available,
    string? Model,
    long? LatencyMs,
    string? Error);

/// <summary>
/// Admin paneli için sağlayıcı durumu — Ollama'ya gerçek bağlantı atar (kısa timeout),
/// Gemini için yalnızca konfigürasyon kontrolü yapar (API çağrısı = kota harcar).
/// </summary>
public class AiProviderHealthService(IHttpClientFactory httpClientFactory, IOptions<AiOptions> options, ILogger<AiProviderHealthService> logger)
    : IAiProviderHealthService
{
    /// <summary>Varsayılan yerel modeli (Qwen 3.5) çalıştırabilen ilk Ollama sürümü.</summary>
    private static readonly Version MinOllamaVersion = new(0, 40);

    private readonly AiOptions _options = options.Value;

    public async Task<IReadOnlyList<AiProviderHealth>> CheckAsync(CancellationToken ct = default) => [await CheckOllamaAsync(ct), CheckGemini()];

    private async Task<AiProviderHealth> CheckOllamaAsync(CancellationToken ct)
    {
        var ollama = _options.Ollama;
        var models = new[] { ollama.Model, ollama.VisionModel }.Where(m => !string.IsNullOrWhiteSpace(m)).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        if (models.Count == 0) return new AiProviderHealth("ollama", false, false, null, null, "Devre dışı (Ai:Ollama:Model boş).");

        var clock = Stopwatch.StartNew();
        try
        {
            using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            cts.CancelAfter(TimeSpan.FromSeconds(Math.Max(2, ollama.ConnectTimeoutSeconds)));
            var client = httpClientFactory.CreateClient("ollama");
            var tags = await client.GetFromJsonAsync<TagsResponse>("/api/tags", cts.Token);
            var version = await client.GetFromJsonAsync<VersionResponse>("/api/version", cts.Token);
            return new AiProviderHealth("ollama", true, true, string.Join(" + ", models), clock.ElapsedMilliseconds, Problem(models, tags, version?.Version));
        }
        catch (Exception ex) when (!ct.IsCancellationRequested)
        {
            logger.LogDebug(ex, "Ollama healthcheck başarısız.");
            return new AiProviderHealth("ollama", true, false, string.Join(" + ", models), clock.ElapsedMilliseconds, $"Ollama erişilemez: {ex.Message}");
        }
    }

    private static string? Problem(List<string> models, TagsResponse? tags, string? version)
    {
        var missing = models.Where(m => tags?.Models?.Any(t => SameModel(t.Name, m)) != true).ToList();
        if (missing.Count == 0) return null;
        var outdated = Version.TryParse(version?.Split('-')[0], out var v) && v < MinOllamaVersion;
        return $"Model yüklü değil: {string.Join(", ", missing.Select(m => $"ollama pull {m}"))}."
            + (outdated ? $" Kurulu Ollama {version}; yeni modeller için önce {MinOllamaVersion} ya da üstüne güncelleyin." : string.Empty);
    }

    /// <summary>"qwen3.5" ile "qwen3.5:latest" aynı modeldir; "qwen3.5:4b" değildir.</summary>
    private static bool SameModel(string? installed, string wanted) =>
        string.Equals(installed, wanted, StringComparison.OrdinalIgnoreCase) || string.Equals(installed, $"{wanted}:latest", StringComparison.OrdinalIgnoreCase);

    private AiProviderHealth CheckGemini()
    {
        var gemini = _options.Gemini;
        var model = string.IsNullOrWhiteSpace(gemini.StrongModel) ? gemini.Model : $"{gemini.Model} + {gemini.StrongModel}";
        if (!gemini.Enabled) return new AiProviderHealth("gemini", false, false, model, null, "Devre dışı (Ai:Gemini:Enabled=false).");
        if (string.IsNullOrWhiteSpace(gemini.ApiKey)) return new AiProviderHealth("gemini", true, false, model, null, "API key tanımlı değil.");
        // Gerçek ping yapılmıyor — her healthcheck'te kota yakmamak için.
        return new AiProviderHealth("gemini", true, true, model, null, null);
    }

    private sealed record TagsResponse([property: JsonPropertyName("models")] List<TagModel>? Models);
    private sealed record TagModel([property: JsonPropertyName("name")] string? Name);
    private sealed record VersionResponse([property: JsonPropertyName("version")] string? Version);
}
