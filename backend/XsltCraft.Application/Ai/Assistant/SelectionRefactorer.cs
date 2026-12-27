using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.RegularExpressions;

using XsltCraft.Application.Ai.Chat;
using XsltCraft.Application.Ai.Source;

namespace XsltCraft.Application.Ai.Assistant;

public interface ISelectionRefactorer
{
    /// <summary>Seçimin yeni hâlini tek <c>```xslt</c> bloğunda akıtır (istemci bloğu seçimin yerine koyar).</summary>
    IAsyncEnumerable<AiChunk> RunAsync(string? xslt, string selection, string goal, CancellationToken ct);
}

/// <summary>Editördeki "seçimi iyileştir" komutu: seçim ve kullandığı değişkenlerin tanımı gider, tek cevap döner.</summary>
public sealed partial class SelectionRefactorer(IAiProviderRouter router) : ISelectionRefactorer
{
    private const int DefinitionBudget = 3_000;
    private const int MaxSelectionChars = 30_000;
    private const int MaxGoalChars = 2_000;

    public async IAsyncEnumerable<AiChunk> RunAsync(string? xslt, string selection, string goal, [EnumeratorCancellation] CancellationToken ct)
    {
        var clock = Stopwatch.StartNew();
        var view = new XsltModelView(XsltNodeIndex.Build(selection));
        var shortened = view.Shorten();
        if (shortened.Length > MaxSelectionChars)
        {
            yield return AiChunk.Error("selection_too_large", "Seçim çok uzun. Daha küçük bir bölüm seçip yeniden deneyin.");
            yield break;
        }
        var request = new StringBuilder();
        if (Definitions(xslt, selection) is { Length: > 0 } definitions)
            request.Append("<definitions note=\"declared elsewhere in the template; do not repeat them\">\n").Append(definitions).Append("</definitions>\n");
        request.Append("<selection>\n").Append(shortened).Append("\n</selection>\n<goal>\n").Append(goal.Length > MaxGoalChars ? goal[..MaxGoalChars] : goal).Append("\n</goal>");
        List<AiChatMessage> messages = [new(AiChatRole.System, PromptLibrary.Refactor), new(AiChatRole.User, request.ToString())];

        var failures = new List<string>();
        var line = new StringBuilder();
        var conversation = new AiConversation(await router.ResolveAsync(withImages: false, ct));
        await foreach (var e in conversation.AskAsync(messages, AiModelTier.Standard, ct))
        {
            switch (e)
            {
                case AiReplyEvent.Switched s: failures.Add($"{s.From.Name}:{s.Error.Code}"); break;
                case AiReplyEvent.Restarted:
                    line.Clear();
                    yield return AiChunk.FullText(string.Empty);
                    break;
                case AiReplyEvent.Text t:
                    // Yer tutucu iki parçaya bölünebildiği için satır satır geri açılır.
                    line.Append(t.Value);
                    if (line.ToString().LastIndexOf('\n') is >= 0 and var end)
                    {
                        yield return AiChunk.Delta(view.Expand(line.ToString(0, end + 1)));
                        line.Remove(0, end + 1);
                    }
                    break;
                case AiReplyEvent.Ended x:
                    if (line.Length > 0) yield return AiChunk.Delta(view.Expand(line.ToString()));
                    line.Clear();
                    yield return new AiChunk
                    {
                        Type = "done",
                        Provider = x.Provider.Name,
                        Model = x.End.Model,
                        Ms = clock.ElapsedMilliseconds,
                        Stats = new AiRunStats(1, x.End.InputTokens, x.End.OutputTokens, 0, null, 1, failures),
                    };
                    break;
            }
        }
    }

    private static string Definitions(string? xslt, string selection)
    {
        if (string.IsNullOrWhiteSpace(xslt)) return string.Empty;
        var used = VariableRe().Matches(selection).Select(m => m.Groups[1].Value).ToHashSet(StringComparer.Ordinal);
        if (used.Count == 0) return string.Empty;
        var index = XsltNodeIndex.Build(xslt);
        var view = new XsltModelView(index);
        var sb = new StringBuilder();
        foreach (var r in index.Refs.Where(r => r.Attribute == "name" && r.Node.Name is "xsl:variable" or "xsl:param" && used.Contains(r.Value)))
        {
            if (view.VisibleChars(r.Node.Start, r.Node.End) > DefinitionBudget) continue;
            var text = view.Render(r.Node.Start, r.Node.End);
            if (sb.Length + text.Length > DefinitionBudget) break;
            sb.Append(text);
        }
        return sb.ToString();
    }

    [GeneratedRegex(@"\$([\w.-]+)")]
    private static partial Regex VariableRe();
}
