using System.Runtime.CompilerServices;

namespace XsltCraft.Application.Ai.Chat;

internal abstract record AiReplyEvent
{
    internal sealed record Text(string Value) : AiReplyEvent;

    /// <summary>Cevap yarıda kesildi; o ana kadar gelen metin geçersizdir, cevap baştan alınır.</summary>
    internal sealed record Restarted : AiReplyEvent;

    /// <summary>Denenen model cevap veremedi, sıradakine geçildi.</summary>
    internal sealed record Switched(IAiAssistantProvider From, IAiAssistantProvider To, AiProviderException Error) : AiReplyEvent;

    internal sealed record Ended(IAiAssistantProvider Provider, AiReplyEnd End) : AiReplyEvent;
}

/// <summary>
/// Bir istek boyunca model seçimi. Modeller sırayla denenir; geçici hatada (sunucu hatası, yarıda kesilen cevap) aynı
/// model bir kez daha denenir. Yine cevap veremeyen model bu istek süresince bir daha denenmez.
/// </summary>
internal sealed class AiConversation(IReadOnlyList<IAiAssistantProvider> providers)
{
    private static readonly TimeSpan RetryDelay = TimeSpan.FromSeconds(1);

    private readonly HashSet<(string Provider, AiModelTier Tier)> _failed = [];

    public async IAsyncEnumerable<AiReplyEvent> AskAsync(
        IReadOnlyList<AiChatMessage> messages, AiModelTier tier, [EnumeratorCancellation] CancellationToken ct)
    {
        (IAiAssistantProvider Provider, AiProviderException Error)? previous = null;
        foreach (var (provider, candidateTier) in Candidates(tier).ToList())
        {
            if (_failed.Contains((provider.Name, candidateTier))) continue;
            if (previous is { } p && !ReferenceEquals(p.Provider, provider)) yield return new AiReplyEvent.Switched(p.Provider, provider, p.Error);

            for (var retried = false; ; retried = true)
            {
                AiProviderException? error = null;
                var started = false;
                await using (var parts = provider.StreamAsync(messages, candidateTier, ct).GetAsyncEnumerator(ct))
                {
                    while (true)
                    {
                        try
                        {
                            if (!await parts.MoveNextAsync()) break;
                        }
                        catch (Exception ex) when (!ct.IsCancellationRequested)
                        {
                            error = ex as AiProviderException ?? new AiProviderException("provider_error", $"{provider.DisplayName} cevap veremedi.", inner: ex);
                            break;
                        }
                        if (parts.Current.Text.Length > 0)
                        {
                            started = true;
                            yield return new AiReplyEvent.Text(parts.Current.Text);
                        }
                        if (parts.Current.End is not { } end) continue;
                        yield return new AiReplyEvent.Ended(provider, end);
                        yield break;
                    }
                }

                if (started) yield return new AiReplyEvent.Restarted();
                error ??= new AiProviderException("empty_reply", $"{provider.DisplayName} boş cevap verdi.", transient: true);
                if (error.Transient && !retried)
                {
                    await Task.Delay(RetryDelay, ct);
                    continue;
                }
                previous = (provider, error);
                Exclude(provider, candidateTier, error);
                break;
            }
        }
        throw previous?.Error ?? new AiProviderException("provider_unavailable", "Şu an kullanılabilir bir AI modeli yok.");
    }

    private void Exclude(IAiAssistantProvider provider, AiModelTier tier, AiProviderException error)
    {
        _failed.Add((provider.Name, tier));
        if (!error.ProviderDown) return;
        foreach (var t in Enum.GetValues<AiModelTier>()) _failed.Add((provider.Name, t));
    }

    /// <summary>Sağlayıcı önceliği korunur; aynı sağlayıcıda önce istenen, sonra diğer güç denenir.</summary>
    private IEnumerable<(IAiAssistantProvider Provider, AiModelTier Tier)> Candidates(AiModelTier tier)
    {
        AiModelTier[] order = tier == AiModelTier.Strong ? [AiModelTier.Strong, AiModelTier.Standard] : [AiModelTier.Standard, AiModelTier.Strong];
        return providers.SelectMany(p => order.Where(p.Supports).Select(t => (p, t)));
    }
}
