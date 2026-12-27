using Microsoft.Extensions.Options;

using XsltCraft.Application.Ai;
using XsltCraft.Application.Ai.Chat;
using XsltCraft.Application.Ai.Vision;

namespace XsltCraft.Infrastructure.Ai;

/// <summary>
/// Sağlayıcı sırası: yönetici tercihi (DB bayrağı öncelikli, appsettings yedek) + sağlayıcıların ayar/görsel durumu →
/// <see cref="ProviderRouting"/>. Bayrak okumaları AiFeatureFlagService'in 15 sn'lik cache'inden gelir.
/// </summary>
public class AiProviderRouter(IEnumerable<IAiAssistantProvider> providers, IAiFeatureFlagService flags, IOptions<AiOptions> options)
    : IAiProviderRouter, IAiVisionAvailability
{
    private readonly IReadOnlyList<IAiAssistantProvider> _providers = [.. providers.Where(p => p.IsConfigured)];
    private readonly AiOptions _options = options.Value;

    public async Task<IReadOnlyList<IAiAssistantProvider>> ResolveAsync(bool withImages, CancellationToken ct = default)
    {
        var names = withImages ? await ResolveProvidersAsync(ct) : ProviderRouting.Order(await PreferredAsync(ct));
        return [.. names.Select(name => _providers.FirstOrDefault(p => p.Name == name)).OfType<IAiAssistantProvider>()];
    }

    public async Task<IReadOnlyList<string>> ResolveProvidersAsync(CancellationToken ct = default)
    {
        var enabled = await flags.GetBoolAsync(AiFlagKeys.VisionEnabled, ct) ?? _options.Vision.Enabled;
        if (!enabled) return [];

        return ProviderRouting.ResolveVision(
            await PreferredAsync(ct),
            ollamaVision: SupportsVision("ollama"),
            geminiVision: SupportsVision("gemini"),
            geminiFallback: await flags.GetBoolAsync(AiFlagKeys.VisionGeminiFallback, ct) ?? _options.Vision.GeminiFallback);
    }

    private async Task<string> PreferredAsync(CancellationToken ct) =>
        await flags.GetStringAsync(AiFlagKeys.PreferredProvider, ct) ?? _options.PreferredProvider;

    private bool SupportsVision(string name) => _providers.Any(p => p.Name == name && p.SupportsVision);
}
