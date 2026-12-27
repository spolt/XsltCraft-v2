using XsltCraft.Application.Ai;
using XsltCraft.Application.Ai.Assistant;

namespace XsltCraft.Application.Tests.Ai.Assistant;

public class SelectionRefactorerTests
{
    [Fact]
    public async Task ReplyCutInTheMiddle_IsTakenFromTheStart_NotAppended()
    {
        const string reply = "```xslt\n<td>\n    <b>Toplam</b>\n</td>\n```\n";
        var refactorer = new SelectionRefactorer(new FixedRouter(new ScriptedProvider("m", reply) { BreakOnceAfter = 3 }));

        var shown = string.Empty;
        await foreach (var chunk in refactorer.RunAsync(null, "<td>Toplam</td>", "Kalın yap", CancellationToken.None))
            shown = chunk.Type switch { "delta" => shown + chunk.Text, "text" => chunk.Text!, _ => shown };

        Assert.Equal(reply, shown);
    }
}
