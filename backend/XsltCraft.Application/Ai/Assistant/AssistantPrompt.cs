using System.Text;

using XsltCraft.Application.Ai.Chat;

namespace XsltCraft.Application.Ai.Assistant;

/// <summary>Bir turun mesaj dizisi: sistem kuralları, kısa geçmiş, bağlam + istek.</summary>
internal static class AssistantPrompt
{
    public static List<AiChatMessage> Build(AssistantTurn turn, TemplateContext? context)
    {
        var system = turn.Images.Count > 0 ? $"{PromptLibrary.Assistant}\n\n{PromptLibrary.Vision}" : PromptLibrary.Assistant;
        return
        [
            new AiChatMessage(AiChatRole.System, system),
            .. turn.History.Select(Past),
            new AiChatMessage(AiChatRole.User, Request(turn, context), turn.Images.Count > 0 ? turn.Images : null),
        ];
    }

    private static string Request(AssistantTurn turn, TemplateContext? context)
    {
        var sb = new StringBuilder();
        sb.Append(context?.Render() ?? "<template>none: the user has not opened a template yet. If the request needs one, ask them to load an XSLT first.</template>\n");
        if (turn.Retry)
            sb.Append("<retry>Your previous answer to this request did not do what the user wanted. Look at another place or solve it another way.</retry>\n");
        var question = string.IsNullOrWhiteSpace(turn.Question) ? "(mesaj yok; ekran görüntüsünü şablonla karşılaştır ve gördüğün sorunu söyle)" : turn.Question;
        return sb.Append("<request>\n").Append(question).Append("\n</request>").ToString();
    }

    private static AiChatMessage Past(AssistantMessage m)
    {
        var note = m switch
        {
            { FromUser: true, ImageCount: > 0 } => $"[{m.ImageCount} screenshot(s) were attached; they are no longer available]",
            { FromUser: false, Lines.Count: > 0, Applied: true } => $"[the user applied this change; it is now at line(s) {string.Join(", ", m.Lines)}]",
            { FromUser: false, Lines.Count: > 0 } => $"[you proposed a change at line(s) {string.Join(", ", m.Lines)}; the user has not applied it]",
            _ => string.Empty,
        };
        return new AiChatMessage(m.FromUser ? AiChatRole.User : AiChatRole.Assistant, note.Length == 0 ? m.Content : $"{m.Content}\n{note}".Trim());
    }
}
