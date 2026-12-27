using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.RegularExpressions;

using XsltCraft.Application.Ai.Chat;
using XsltCraft.Application.Ai.Edits;
using XsltCraft.Application.Ai.Retrieval;
using XsltCraft.Application.Xslt.Execution;

namespace XsltCraft.Application.Ai.Assistant;

/// <summary>
/// Soru turu: ilgili satırlar modelsiz bulunur → dar bağlam modele gider → düzenleme blokları şablona yerleştirilir →
/// sonuç derlenir → sorun varsa modele geri bildirilip düzelttirilir. Şablonu kendisi değiştirmez; kullanıcı uygular.
/// </summary>
public sealed partial class AssistantSession(IAiProviderRouter router, IXsltExecutionService execution) : IAssistantSession
{
    private const int MaxNeedRounds = 2;
    private const int MaxRepairRounds = 2;

    public async IAsyncEnumerable<AiChunk> RunAsync(AssistantTurn turn, [EnumeratorCancellation] CancellationToken ct)
    {
        var clock = Stopwatch.StartNew();
        yield return AiChunk.Status("Şablon inceleniyor…");
        var run = new Run(await router.ResolveAsync(turn.Images.Count > 0, ct), execution, turn.Bounded());
        if (run.Context is { Lines.Count: > 0 } found) yield return new AiChunk { Type = "context", Lines = found.Lines };
        yield return AiChunk.Status("Yanıt hazırlanıyor…");

        EditAttempt? best = null;
        var reply = run.Reply;
        while (true)
        {
            await foreach (var chunk in run.AskAsync(hasProposal: best is { Rank: >= 2 }, ct)) yield return chunk;
            if (run.Failure is { } failure)
            {
                yield return AiChunk.Notice($"{failure.Message} Öneri düzeltilemeden gösteriliyor; uygulamadan önce farkı inceleyin.");
                break;
            }
            reply = run.Reply;
            if (run.Context is null) break;

            if (reply.Edits.Count == 0 && reply.NeededRanges.Count > 0 && run.NeedRounds < MaxNeedRounds)
            {
                run.NeedRounds++;
                var (text, lines) = run.Context.RenderRequested(reply.NeededRanges);
                if (lines.Count > 0) yield return new AiChunk { Type = "context", Lines = lines };
                yield return AiChunk.Status("İlgili satırlara bakılıyor…");
                run.Say($"Requested lines:\n<code>\n{text}</code>\nNow answer the request.");
                continue;
            }
            if (reply.Edits.Count == 0 && !reply.Truncated)
            {
                // Düzeltme turunda blok yazmadıysa model vazgeçmiştir: derlenmeyen önceki öneri verilmez.
                if (best is { Rank: <= 1 }) best = null;
                else if (best is not null) break;
                // Bazı modeller değişikliği anlatıp bloğu yazmayı unutur; bir kez hatırlatılır.
                if (run.Truncated || run.Nudged || run.RepairRounds > 0 || !run.Intent.WantsChange) break;
                run.Nudged = true;
                run.Say("You wrote no edit block. If the user asked for a change, write your answer again with the edit blocks. If it was a question or no change is possible, repeat your answer as it is.");
                continue;
            }

            yield return AiChunk.Status("Değişiklik denetleniyor…");
            var attempt = await run.Evaluator!.EvaluateAsync(reply, ct);
            if (best is null || attempt.Rank >= best.Rank) best = attempt;
            if (attempt.Problem is null || run.RepairRounds >= MaxRepairRounds) break;

            run.RepairRounds++;
            if (run.RepairRounds == MaxRepairRounds) run.Tier = AiModelTier.Strong;
            yield return AiChunk.Status("Değişiklik düzeltiliyor…");
            run.Say($"{attempt.Problem}\nWrite all edit blocks again, corrected.");
        }

        var delivered = best is { Plan.Edits.Count: > 0 } ? best : null;
        var finalText = Tidy(delivered?.Text ?? reply.Text);
        if (delivered is not null && finalText.Length == 0) finalText = "İstediğiniz değişikliği hazırladım.";
        if (delivered is null && best is not null)
        {
            // Ortada öneri yokken modelin "değiştirdim" cümlesi yanıltır.
            if (run.Intent.WantsChange || finalText.Length == 0) finalText = "İstediğiniz değişikliği hazırlayamadım.";
            yield return AiChunk.Notice("Değişikliğin yeri şablonda kesinleştirilemedi, bu yüzden uygulanacak bir öneri yok. Yazının ekrandaki adını yazarak ya da editörde ilgili satırları seçerek yeniden sorabilirsiniz.");
        }
        if (run.Truncated) yield return AiChunk.Notice(delivered is null ? "Cevap yarıda kesildi." : "Cevap yarıda kesildi; önerilen değişiklik eksik olabilir.");
        // Model blok yazmadan "değiştirdim" demiş olabilir.
        else if (best is null && run.Intent.WantsChange && (run.Nudged || run.RepairRounds > 0)) yield return AiChunk.Notice("Bu cevapta uygulanacak bir değişiklik yok; şablon değişmedi.");
        if (finalText.Length == 0)
            finalText = run.Intent.WantsChange
                ? "Bu değişikliği hazırlayamadım. İsteği daha küçük bir adımla (tek satır ya da tek kolon) ya da editörde ilgili satırları seçerek yeniden deneyin."
                : "Bu soruya cevap üretemedim. Soruyu biraz daha ayrıntılı yazar mısınız?";
        if (finalText != run.Shown.Trim()) yield return AiChunk.FullText(finalText);
        if (delivered is not null) yield return EditsChunk(delivered);
        yield return new AiChunk
        {
            Type = "done",
            Provider = run.Provider,
            Model = run.Model,
            Ms = clock.ElapsedMilliseconds,
            Stats = run.Stats(delivered),
        };
    }

    private static AiChunk EditsChunk(EditAttempt attempt)
    {
        var warnings = new List<string>();
        if (attempt.Plan.Failures.Count > 0) warnings.Add($"Önerinin {attempt.Plan.Failures.Count} parçası şablonda kesin bulunamadığı için eklenmedi.");
        if (attempt.Warning is not null) warnings.Add(attempt.Warning);
        else if (attempt.Verdict?.Diagnostic is { } error) warnings.Add($"Bu değişiklikle şablon derlenmiyor: {EditEvaluator.Where(error)}");
        return new AiChunk
        {
            Type = "edits",
            Edits = [.. attempt.Plan.Edits.Select(e => new AiEdit(e.Start, e.StartLine, e.EndLine, e.OldText, e.NewText))],
            Verified = attempt.Verdict?.State ?? AiEditCheck.Skipped,
            Warnings = warnings.Count > 0 ? warnings : null,
        };
    }

    /// <summary>Geçmişe eklenen köşeli notları model taklit ederse kullanıcıya gösterilmez.</summary>
    private static string Tidy(string text) => HistoryNoteRe().Replace(text, string.Empty).Trim();

    [GeneratedRegex(@"^\[(?:the user applied|you proposed)[^\]\n]*\]\s*$", RegexOptions.Multiline | RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex HistoryNoteRe();

    /// <summary>Bir isteğin değişen durumu: konuşma, gösterilen metin, harcanan turlar.</summary>
    private sealed class Run
    {
        private readonly AiConversation _conversation;
        private readonly List<AiChatMessage> _messages;
        private readonly List<string> _failures = [];
        private readonly StringBuilder _shown = new();
        private int _calls, _inputTokens, _outputTokens;

        public Run(IReadOnlyList<IAiAssistantProvider> providers, IXsltExecutionService execution, AssistantTurn turn)
        {
            _conversation = new AiConversation(providers);
            Intent = new RequestIntent(turn.Question);
            if (!string.IsNullOrWhiteSpace(turn.Xslt))
            {
                Context = TemplateContext.Create(turn);
                Evaluator = new EditEvaluator(Context, new EditVerifier(execution, turn.UserId), Intent);
            }
            _messages = AssistantPrompt.Build(turn, Context);
            Tier = turn.Retry ? AiModelTier.Strong : AiModelTier.Standard;
        }

        public RequestIntent Intent { get; }
        public TemplateContext? Context { get; }
        public EditEvaluator? Evaluator { get; }
        public AiModelTier Tier { get; set; }
        public ParsedReply Reply { get; private set; } = new(string.Empty, [], [], false);
        public bool Truncated { get; private set; }
        public bool Nudged { get; set; }
        /// <summary>Düzeltme turunda sağlayıcı cevap veremedi; eldeki öneri yine de teslim edilir.</summary>
        public AiProviderException? Failure { get; private set; }
        public int NeedRounds { get; set; }
        public int RepairRounds { get; set; }
        public string? Provider { get; private set; }
        public string? Model { get; private set; }
        public string Shown => _shown.ToString();

        public void Say(string feedback) => _messages.Add(new AiChatMessage(AiChatRole.User, feedback));

        /// <summary>Bir model turu. Metin yalnız henüz bir şey gösterilmediyse canlı akar; sonraki turlar sonda tek seferde yazılır.</summary>
        public async IAsyncEnumerable<AiChunk> AskAsync(bool hasProposal, [EnumeratorCancellation] CancellationToken ct)
        {
            var reply = new StringBuilder();
            var filter = _shown.Length == 0 ? new ReplyStreamFilter() : null;
            Truncated = false;
            _calls++;
            await using var events = _conversation.AskAsync(_messages, Tier, ct).GetAsyncEnumerator(ct);
            while (true)
            {
                try
                {
                    if (!await events.MoveNextAsync()) break;
                }
                catch (AiProviderException ex) when (hasProposal)
                {
                    Failure = ex;
                    yield break;
                }
                switch (events.Current)
                {
                    case AiReplyEvent.Switched s:
                        _failures.Add($"{s.From.Name}:{s.Error.Code}");
                        yield return AiChunk.Notice($"{s.Error.Message} {s.To.DisplayName} deneniyor.");
                        break;
                    case AiReplyEvent.Text t:
                        reply.Append(t.Value);
                        if (filter?.Push(t.Value) is not { Length: > 0 } visible) break;
                        _shown.Append(visible);
                        yield return AiChunk.Delta(visible);
                        break;
                    case AiReplyEvent.Restarted:
                        reply.Clear();
                        filter = _shown.Length == 0 ? new ReplyStreamFilter() : null;
                        break;
                    case AiReplyEvent.Ended x:
                        (Provider, Model, Truncated) = (x.Provider.Name, x.End.Model, x.End.Truncated);
                        _inputTokens += x.End.InputTokens;
                        _outputTokens += x.End.OutputTokens;
                        break;
                }
            }
            Reply = EditBlockParser.Parse(reply.ToString(), Truncated);
            _messages.Add(new AiChatMessage(AiChatRole.Assistant, string.IsNullOrWhiteSpace(reply.ToString()) ? "…" : reply.ToString()));
        }

        public AiRunStats Stats(EditAttempt? delivered) =>
            new(_calls, _inputTokens, _outputTokens, delivered?.Plan.Edits.Count ?? 0, delivered?.Verdict?.State, Context?.Confidence ?? 0, _failures);
    }
}
