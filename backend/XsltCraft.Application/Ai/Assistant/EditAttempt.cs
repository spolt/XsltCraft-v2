using System.Text;
using System.Text.RegularExpressions;

using XsltCraft.Application.Ai.Edits;
using XsltCraft.Application.Ai.Retrieval;
using XsltCraft.Application.Ai.Source;
using XsltCraft.Application.Xslt.Engines;

namespace XsltCraft.Application.Ai.Assistant;

/// <summary>Modelin bir turda önerdiği düzenlemelerin şablona yerleştirilmiş ve denetlenmiş hâli.</summary>
/// <param name="Problem">Modele geri bildirim (İngilizce); <c>null</c> = teslim edilebilir.</param>
internal sealed record EditAttempt(string Text, EditPlan Plan, EditVerdict? Verdict, string? Problem, string? Warning = null)
{
    /// <summary>Tur hakkı bitince en iyi deneme teslim edilir: eksiksiz &gt; derlenen ama eksik &gt; derlenmeyen &gt; hiç.</summary>
    public int Rank => Plan.Edits.Count == 0 ? 0
        : Verdict?.State == AiEditCheck.Failed ? 1
        : Plan.Failures.Count > 0 ? 2
        : 3;
}

/// <summary>Düzenleme bloklarını yerleştirir, sonucu derletir ve sorun varsa modele ne diyeceğini yazar.</summary>
internal sealed partial class EditEvaluator(TemplateContext context, EditVerifier verifier, RequestIntent intent)
{
    /// <summary>Derlenir ama çıktıya hiçbir şey yazmaz; biçim ancak bir HTML elemanında görünür.</summary>
    private static readonly EditCaution LostStyle = new(
        "An xsl: element cannot carry a style or class attribute; it has no effect on the page. Put the style on the HTML element that wraps the text, or wrap the text in <span style=\"…\">…</span>.",
        "Önerideki biçim sayfada görünmeyebilir: XSLT komutuna yazılmış, HTML elemanına değil.");

    /// <summary>Yeni betik, çerçeve ya da dış adres: istenmeden eklenirse kullanıcı "derlendi" yazısına bakıp fark etmeyebilir.</summary>
    private static readonly EditCaution ActiveContent = new(
        "These edits add a script, an event handler, an embedded frame or an external address. Keep it only if the user asked for exactly that; otherwise leave it out.",
        "Bu öneri şablona betik ya da dış adres ekliyor. Uygulamadan önce farkı inceleyin.");

    private readonly EditApplier _applier = new(context.Index, context.View);
    private readonly QrDataGuard? _qrData = context.IsAboutQrData ? null : new(context.Index);
    private EditVerdict? _original;
    private readonly HashSet<string> _asked = new(StringComparer.Ordinal);

    public async Task<EditAttempt> EvaluateAsync(ParsedReply reply, CancellationToken ct)
    {
        var placed = _applier.Resolve(reply.Edits);
        var plan = _qrData?.Keep(placed) ?? placed;
        var qrDataKept = plan.Edits.Count < placed.Edits.Count;
        if (reply.Truncated)
            return new(reply.Text, plan with { Edits = [] }, null, "Your reply was cut off because it was too long. Write smaller blocks: DELETE needs only the opening line, SEARCH only the lines that change.");
        if (plan.Edits.Count == 0)
            return new(reply.Text, plan, null, plan.Failures.Count > 0 ? context.Describe(plan.Failures)
                : qrDataKept ? "Those lines are the hidden QR code data; they print nothing and must stay as they are. Edit the printed text the user asked about."
                : "The new text equals the old one; nothing changes.");

        // Yarısı uygulanmış yer değiştirme tabloyu bozar; eksiği olan deneme hiç teslim edilmez.
        if (intent.WantsMove && plan.Failures.Count > 0)
            return new(reply.Text, plan with { Edits = [] }, null, context.Describe(plan.Failures)
                + (reply.Edits.Any(b => b.Kind == EditKind.Move) ? string.Empty : "To change the order of existing rows, cells or boxes do not retype them; write MOVE <line> BEFORE|AFTER <line> for each.\n"));

        var changed = plan.ApplyTo(context.Index.Source);
        var verdict = await verifier.VerifyAsync(changed, ct);
        var problems = new StringBuilder();
        if (plan.Failures.Count > 0) problems.Append(context.Describe(plan.Failures));
        string? warning = null;
        if (verdict is { State: AiEditCheck.Failed, Diagnostic: { } error })
        {
            // Hata değişiklikten önce de varsa ve kullanıcı onu sormadıysa düzenleme suçlu değildir.
            _original ??= await verifier.VerifyAsync(context.Index.Source, ct);
            var unrelated = !intent.WantsFix && _original.Diagnostic?.Message == error.Message;
            if (unrelated) warning = $"Şablon bu değişiklikten önce de derlenmiyordu: {Where(error)}";
            else problems.Append(DescribeError(changed, error));
        }
        if (intent.WantsMove && plan.Failures.Count == 0 && plan.Edits.All(e => e.NewText.Length == 0))
        {
            problems.Append("These edits only delete the element; the user wants it at another place. Use MOVE <its line> BEFORE|AFTER <line>.\n");
            warning ??= "Bu öneri ilgili bölümü taşımıyor, yalnız siliyor. Uygulamadan önce farkı inceleyin.";
        }
        // Bu denetimler yanılabilir: modele her biri bir kez sorulur, ısrar ederse karar kullanıcınındır.
        foreach (var caution in CautionsOf(plan))
        {
            warning ??= caution.ForUser;
            if (_asked.Add(caution.ForModel)) problems.Append(caution.ForModel).Append('\n');
        }
        if (qrDataKept) warning ??= "Karekodun gizli verisine dokunulmadı. Onu da değiştirmek için isteğinizde karekodu yazın.";
        return new(reply.Text, plan, verdict, problems.Length == 0 ? null : problems.ToString(), warning);
    }

    /// <summary>Derlemenin göremediği, büyük olasılıkla istenmeyen sonuçlar.</summary>
    private IEnumerable<EditCaution> CautionsOf(EditPlan plan)
    {
        foreach (var caution in plan.Cautions) yield return caution;
        if (plan.Edits.Any(e => StyledCommandRe().Count(e.NewText) > StyledCommandRe().Count(e.OldText))) yield return LostStyle;
        if (plan.Edits.Sum(e => ActiveContentRe().Count(e.NewText) - ActiveContentRe().Count(e.OldText)) > 0) yield return ActiveContent;
        if (context.ShiftedColumn(plan.Edits) is { } column) yield return ShiftOf(column);
        if (_qrData?.IsLostIn(plan.Edits) == true) yield return QrDataGuard.Loss;
        if (intent.WantsFirst && TableLayout.MissedEdge(context.Index, plan.Edits, last: false) is { } first) yield return NotAtEdge("first", $"BEFORE {first}", "ilk");
        if (intent.WantsLast && TableLayout.MissedEdge(context.Index, plan.Edits, last: true) is { } last) yield return NotAtEdge("last", $"AFTER {last}", "son");
    }

    private static EditCaution ShiftOf(TableColumn column) => new(
        $"The table gets out of line: these edits add, remove or move cells in the header row and in the value row differently. Column \"{column.Label}\": header cell at line {column.Header.StartLine}, value cell at line {string.Join(", ", column.Values.Select(v => v.StartLine))}. Give every one of these rows the same change.",
        $"Tablonun başlık satırı ile değer satırı aynı biçimde değişmedi; \"{column.Label}\" kolonu kayabilir. Uyguladıktan sonra önizlemeyi kontrol edin.");

    private static EditCaution NotAtEdge(string edge, string target, string edgeForUser) => new(
        $"The user wants it in the {edge} place, but after these edits it is not the {edge} one there. Write only the MOVE block(s) for what the user named, with the target {target}; in a table column every value row needs its own MOVE to the {edge} cell of that row.",
        $"Taşınan bölüm tablonun {edgeForUser} sırasına gelmedi. Uygulamadan önce farkı inceleyin.");

    private static string DescribeError(string changed, XsltDiagnostic error)
    {
        var sb = new StringBuilder("With these edits the template does not compile: ").Append(error.Message).Append('\n');
        var index = XsltNodeIndex.Build(changed);
        if (error.Line < 1 || error.Line > index.LineCount || index.IsLongLine(error.Line)) return sb.ToString();
        return sb.Append("The edited template around line ").Append(error.Line).Append(":\n")
            .Append(new XsltModelView(index).RenderLines(Math.Max(1, error.Line - 4), Math.Min(index.LineCount, error.Line + 3))).ToString();
    }

    public static string Where(XsltDiagnostic error) => error.Line > 0 ? $"{error.Message} (satır {error.Line})" : error.Message;

    [GeneratedRegex(@"<xsl:[\w-]+(?:\s+(?!style\b|class\b)[\w:.-]+\s*=\s*(?:""[^""]*""|'[^']*'))*\s+(?:style|class)\s*=")]
    private static partial Regex StyledCommandRe();

    [GeneratedRegex(@"<(?:script|iframe|object|embed)\b|\son[a-z]+\s*=|javascript:|\b(?:src|href)\s*=\s*[""']\s*(?:https?:)?//", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex ActiveContentRe();
}
