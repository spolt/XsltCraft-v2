using System.Runtime.CompilerServices;

using XsltCraft.Application.Ai.Chat;

namespace XsltCraft.Application.Tests.Ai.Assistant;

/// <summary>Sırayla verilen cevapları akıtan sahte model; kendisine gönderilen mesajları saklar.</summary>
internal sealed class ScriptedProvider(string name, params string[] replies) : IAiAssistantProvider
{
    private readonly Queue<string> _replies = new(replies);

    public List<(AiModelTier Tier, string Request)> Calls { get; } = [];
    /// <summary>Her çağrıda fırlatılır.</summary>
    public AiProviderException? Failure { get; init; }
    /// <summary>İlk çağrı bu kadar parçadan sonra geçici hatayla kesilir.</summary>
    public int? BreakOnceAfter { get; set; }
    public bool CutOff { get; init; }
    /// <summary>Hazır cevaplar bitince kota hatası verir.</summary>
    public bool FailWhenOutOfReplies { get; init; }

    public string Name => name;
    public string DisplayName => name;
    public bool IsConfigured => true;
    public bool SupportsVision => false;
    public bool Supports(AiModelTier tier) => true;

    public async IAsyncEnumerable<AiReplyPart> StreamAsync(
        IReadOnlyList<AiChatMessage> messages, AiModelTier tier, [EnumeratorCancellation] CancellationToken ct)
    {
        await Task.Yield();
        Calls.Add((tier, string.Join("\n---\n", messages.Skip(1).Select(m => $"{m.Role}: {m.Content}"))));
        if (Failure is not null) throw Failure;
        if (FailWhenOutOfReplies && _replies.Count == 0) throw new AiProviderException("x_rate_limited", "Kullanım sınırı doldu.");
        var (breakAfter, sent) = (BreakOnceAfter, 0);
        BreakOnceAfter = null;
        // Küçük parçalar: akış süzgeci blok işaretlerini bölünmüş de tanımalı.
        foreach (var part in (breakAfter is null ? _replies.Dequeue() : _replies.Peek()).Chunk(7))
        {
            if (sent++ == breakAfter) throw new AiProviderException("x_stalled", "Kesildi.", transient: true);
            yield return new AiReplyPart(new string(part));
        }
        yield return new AiReplyPart(string.Empty, new AiReplyEnd($"{name}-model", CutOff, 100, 20));
    }
}

internal sealed class FixedRouter(params IAiAssistantProvider[] providers) : IAiProviderRouter
{
    public Task<IReadOnlyList<IAiAssistantProvider>> ResolveAsync(bool withImages, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<IAiAssistantProvider>>(providers);
}
