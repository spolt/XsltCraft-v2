namespace XsltCraft.Application.Ai.Assistant;

/// <summary>Editördeki şablon üzerinde bir soruyu cevaplar ya da istenen değişikliği hazırlar.</summary>
public interface IAssistantSession
{
    /// <summary>Akış <c>done</c> ya da <c>error</c> ile biter. Hiçbir model cevap veremezse <see cref="Chat.AiProviderException"/> fırlar.</summary>
    IAsyncEnumerable<AiChunk> RunAsync(AssistantTurn turn, CancellationToken ct);
}
