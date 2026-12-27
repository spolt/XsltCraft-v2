using XsltCraft.Application.Xslt.Engines;
using XsltCraft.Application.Xslt.Execution;

namespace XsltCraft.Application.Ai.Assistant;

/// <param name="State"><see cref="AiEditCheck"/> değerlerinden biri.</param>
internal sealed record EditVerdict(string State, XsltDiagnostic? Diagnostic = null);

/// <summary>Düzenlenmiş şablonu kullanıcıya vermeden önce gerçek motorda derler (izole, editör önizlemesiyle aynı yol).</summary>
internal sealed class EditVerifier(IXsltExecutionService execution, Guid userId)
{
    private const int BusyRetries = 3;
    private static readonly TimeSpan BusyDelay = TimeSpan.FromMilliseconds(400);

    public async Task<EditVerdict> VerifyAsync(string xslt, CancellationToken ct)
    {
        for (var attempt = 0; ; attempt++)
        {
            var result = await execution.ExecuteAsync(new XsltRunRequest(XsltRoute.Raw, xslt, null, XsltOperation.Validate, userId), ct);
            switch (result.Diagnostic?.Kind)
            {
                case null: return new EditVerdict(AiEditCheck.Compiled);
                // Kullanıcının kendi önizlemesi o an çalışıyor olabilir; kısa bekleme genelde yeter.
                case XsltFailureKind.Busy or XsltFailureKind.UserBusy when attempt < BusyRetries:
                    await Task.Delay(BusyDelay, ct);
                    break;
                case XsltFailureKind.Busy or XsltFailureKind.UserBusy or XsltFailureKind.EngineUnavailable or XsltFailureKind.EngineCrashed
                    or XsltFailureKind.EngineInternal or XsltFailureKind.Timeout or XsltFailureKind.MemoryLimit:
                    return new EditVerdict(AiEditCheck.Skipped);
                default: return new EditVerdict(AiEditCheck.Failed, result.Diagnostic);
            }
        }
    }
}
