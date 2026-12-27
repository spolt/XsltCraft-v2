using System.Security.Claims;
using System.Text;
using System.Text.Json;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;

using XsltCraft.Application.Ai;
using XsltCraft.Application.Ai.Assistant;
using XsltCraft.Application.Ai.Chat;
using XsltCraft.Application.Ai.Vision;
using XsltCraft.Application.Interfaces;
using XsltCraft.Domain.Entities;
using XsltCraft.Infrastructure.Ai;

namespace XsltCraft.Controllers;

[ApiController]
[Route("api/ai")]
[Authorize]
public class AiAssistantController : ControllerBase
{
    private readonly IAssistantSession _session;
    private readonly ISelectionRefactorer _refactorer;
    private readonly IAiFeatureFlagService _flag;
    private readonly IUsageQuotaService _quota;
    private readonly IAiFeedbackService _feedback;
    private readonly IAiVisionGate _visionGate;
    private readonly IAiVisionAvailability _visionAvailability;
    private readonly VisionOptions _vision;
    private readonly ILogger<AiAssistantController> _logger;

    /// <summary>XSLT+XML+geçmiş ile en fazla 3 görsel (~5,6 MB base64) aynı gövdeyi paylaşır.</summary>
    private const long AssistantMaxBodyBytes = 8 * 1024 * 1024;

    private const string DefaultRefactorGoal = "Seçimi okunabilirlik ve doğruluk açısından iyileştir.";

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull,
    };

    public AiAssistantController(
        IAssistantSession session,
        ISelectionRefactorer refactorer,
        IAiFeatureFlagService flag,
        IUsageQuotaService quota,
        IAiFeedbackService feedback,
        IAiVisionGate visionGate,
        IAiVisionAvailability visionAvailability,
        IOptions<AiOptions> aiOptions,
        ILogger<AiAssistantController> logger)
    {
        _session = session;
        _refactorer = refactorer;
        _flag = flag;
        _quota = quota;
        _feedback = feedback;
        _visionGate = visionGate;
        _visionAvailability = visionAvailability;
        _vision = aiOptions.Value.Vision;
        _logger = logger;
    }

    /// <summary>AI etkin mi, ekran görüntüsü gönderilebilir mi? UI bu çağrıyla AI butonlarını gizler/gösterir.</summary>
    [HttpGet("status")]
    [AllowAnonymous]
    public async Task<IActionResult> GetStatus(CancellationToken ct)
    {
        var enabled = await _flag.IsEnabledAsync(ct);
        var vision = enabled && (await _visionAvailability.ResolveProvidersAsync(ct)).Count > 0;
        return Ok(new { enabled, vision });
    }

    [HttpPost("assistant")]
    [EnableRateLimiting("ai-assistant")]
    [RequestSizeLimit(AssistantMaxBodyBytes)]
    public async Task Assistant([FromBody] AssistantRequest req, CancellationToken ct)
    {
        var images = req.Images?.Select(i => new AiImagePayload(i.MimeType, i.Data)).ToList() ?? [];
        if (string.IsNullOrWhiteSpace(req.Message) && images.Count == 0)
        {
            Response.StatusCode = StatusCodes.Status400BadRequest;
            await WriteJsonAsync(new { error = "empty_message", message = "Mesaj ya da ekran görüntüsü gerekli." }, ct);
            return;
        }

        await StreamAsync((userId, accepted) => _session.RunAsync(new AssistantTurn
        {
            UserId = userId,
            Question = req.Message ?? string.Empty,
            Xslt = req.Xslt,
            XsltSelection = req.XsltSelection,
            XsltCursorLine = req.XsltCursorLine,
            Xml = req.Xml,
            XmlSelection = req.XmlSelection,
            History = req.History?.Select(ToMessage).ToList() ?? [],
            Images = accepted,
            Retry = req.Retry,
        }, ct), images, ct);
    }

    [HttpPost("refactor-selection")]
    [EnableRateLimiting("ai-assistant")]
    [RequestSizeLimit(AssistantMaxBodyBytes)]
    public Task RefactorSelection([FromBody] RefactorSelectionRequest req, CancellationToken ct)
        => StreamAsync((_, _) => _refactorer.RunAsync(req.Xslt, req.Selection, req.Goal ?? DefaultRefactorGoal, ct), [], ct);

    /// <summary>
    /// AI yanıtı için geri bildirim kaydeder. Kota tüketmez (Free kullanıcı da oy verebilir).
    /// </summary>
    [HttpPost("feedback")]
    public async Task<IActionResult> Feedback([FromBody] AiFeedbackRequest req, CancellationToken ct)
    {
        var userId = GetUserId();
        if (!userId.HasValue) return Unauthorized();

        if (!TryParseRating(req.Rating, out var rating))
            return BadRequest(new { error = "invalid_rating" });
        if (string.IsNullOrWhiteSpace(req.UserMessage) || string.IsNullOrWhiteSpace(req.AssistantAnswer))
            return BadRequest(new { error = "empty_content" });

        var id = await _feedback.RecordAsync(
            userId.Value,
            new AiFeedbackInput(rating, req.UserMessage, req.AssistantAnswer, req.Applied),
            ct);
        return Ok(new { id });
    }

    /// <summary>
    /// Mevcut geri bildirimi günceller (ör. "Uygula" örtük pozitif kaydını kullanıcı sonradan
    /// "işe yaramadı"ya çevirdiğinde). Sahiplik doğrulanır.
    /// </summary>
    [HttpPut("feedback/{id:guid}")]
    public async Task<IActionResult> UpdateFeedback(Guid id, [FromBody] AiFeedbackUpdateRequest req, CancellationToken ct)
    {
        var userId = GetUserId();
        if (!userId.HasValue) return Unauthorized();

        if (!TryParseRating(req.Rating, out var rating))
            return BadRequest(new { error = "invalid_rating" });

        var ok = await _feedback.UpdateAsync(userId.Value, id, rating, req.Applied, ct);
        return ok ? NoContent() : NotFound();
    }

    private static bool TryParseRating(string? value, out AiFeedbackRating rating)
    {
        rating = AiFeedbackRating.Positive;
        if (string.IsNullOrWhiteSpace(value)) return false;
        if (value.Equals("positive", StringComparison.OrdinalIgnoreCase)) { rating = AiFeedbackRating.Positive; return true; }
        if (value.Equals("negative", StringComparison.OrdinalIgnoreCase)) { rating = AiFeedbackRating.Negative; return true; }
        return false;
    }

    private AssistantMessage ToMessage(AssistantMessageDto m) => new(
        !string.Equals(m.Role, "assistant", StringComparison.OrdinalIgnoreCase),
        m.Content ?? string.Empty,
        Math.Clamp(m.ImageCount, 0, _vision.MaxImagesPerMessage),
        m.Lines,
        m.Applied);

    private async Task StreamAsync(
        Func<Guid, IReadOnlyList<AiImageInput>, IAsyncEnumerable<AiChunk>> run, IReadOnlyList<AiImagePayload> images, CancellationToken ct)
    {
        if (!await _flag.IsEnabledAsync(ct))
        {
            Response.StatusCode = StatusCodes.Status403Forbidden;
            await WriteJsonAsync(new { error = "ai_disabled", message = "AI asistan yöneticisi tarafından kapatılmış." }, ct);
            return;
        }

        if (GetUserId() is not { } userId)
        {
            Response.StatusCode = StatusCodes.Status401Unauthorized;
            return;
        }

        // Görsel kapısı kotadan ÖNCE: reddedilen görsel (geçersiz/limit/throttle) günlük hakkı tüketmez.
        IReadOnlyList<AiImageInput> accepted = [];
        if (images.Count > 0)
        {
            var gate = await _visionGate.EvaluateAsync(userId, images, ct);
            if (!gate.Allowed)
            {
                Response.StatusCode = gate.Reason switch
                {
                    VisionDenyReason.RateLimited => StatusCodes.Status429TooManyRequests,
                    VisionDenyReason.CountExceeded when gate.Upgrade => StatusCodes.Status402PaymentRequired,
                    _ => StatusCodes.Status400BadRequest,
                };
                await WriteJsonAsync(new { error = gate.ErrorCode, upgrade = gate.Upgrade ? true : (bool?)null, message = gate.Message }, ct);
                return;
            }
            accepted = gate.Images;
        }

        var check = await _quota.CheckAiAllowedAsync(userId, ct);
        if (!check.Allowed)
        {
            if (check.Reason == QuotaDenyReason.AiRequestLimit)
            {
                // Free kullanıcı günlük 1 soru hakkını doldurdu → Pro'ya yönlendir.
                Response.StatusCode = StatusCodes.Status402PaymentRequired;
                await WriteJsonAsync(new { error = "ai_request_limit", upgrade = true, message = "Günlük 1 AI soru hakkınız doldu. Sınırsız soru ve 50.000 token/gün için XsltCraft Pro'ya geçin." }, ct);
            }
            else
            {
                // Pro kullanıcı günlük token bütçesini doldurdu.
                Response.StatusCode = StatusCodes.Status429TooManyRequests;
                await WriteJsonAsync(new { error = "budget_exceeded", message = "Günlük AI token bütçeniz doldu. Yarın tekrar deneyin." }, ct);
            }
            return;
        }

        Response.StatusCode = StatusCodes.Status200OK;
        Response.ContentType = "application/x-ndjson";
        Response.Headers["Cache-Control"] = "no-cache, no-store";
        Response.Headers["X-Accel-Buffering"] = "no";

        var writer = Response.BodyWriter;
        int textChars = 0, editChars = 0;
        try
        {
            await foreach (var chunk in run(userId, accepted))
            {
                // Kota yalnız kullanıcının gördüğü cevabı sayar; düzeltme turları kullanıcıya yazılmaz.
                switch (chunk.Type)
                {
                    case "delta": textChars += chunk.Text?.Length ?? 0; break;
                    case "text": textChars = chunk.Text?.Length ?? 0; break;
                    case "edits": editChars = chunk.Edits?.Sum(e => e.NewText.Length) ?? 0; break;
                }
                if (chunk.Stats is { } stats) LogRun(chunk, stats);
                await WriteChunkAsync(writer, chunk, ct);
            }
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            // Client disconnect — sessizce çık.
        }
        catch (AiProviderException ex)
        {
            _logger.LogWarning("AI cevabı alınamadı: {Code}.", ex.Code);
            await TryWriteErrorAsync(writer, ex.Code, ex.Message);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "AI streaming sırasında beklenmeyen hata.");
            await TryWriteErrorAsync(writer, "internal_error", "AI yanıtı üretilirken sunucu hatası oluştu.");
        }
        finally
        {
            await writer.CompleteAsync();
            // Cevap üretilen her istek soru sayacını tüketir (Free 1/gün); token de yaklaşık olarak eklenir.
            // Hiçbir sağlayıcı çıktı üretmediyse hak yanmaz — istemci iptali hariç.
            var (countRequest, tokens) = AiUsageAccounting.Compute(
                accepted.Count, textChars + editChars, ct.IsCancellationRequested, _vision.TokenCostPerImage);
            if (countRequest) await _quota.IncrementAiAsync(userId, tokens, CancellationToken.None);
        }
    }

    /// <summary>Cevabın nasıl üretildiği; soru, şablon ya da cevap metni günlüğe yazılmaz.</summary>
    private void LogRun(AiChunk done, AiRunStats stats) => _logger.LogInformation(
        "AI cevabı: {Provider}/{Model} {Ms} ms, {Calls} tur, token {InputTokens}+{OutputTokens}, düzenleme {Edits} ({Verified}), yer güveni {Confidence:0.00}, geçişler [{Failures}].",
        done.Provider, done.Model, done.Ms, stats.Calls, stats.InputTokens, stats.OutputTokens, stats.Edits, stats.Verified, stats.Confidence, string.Join(", ", stats.Failures));

    private static async Task TryWriteErrorAsync(System.IO.Pipelines.PipeWriter writer, string code, string message)
    {
        try { await WriteChunkAsync(writer, AiChunk.Error(code, message), CancellationToken.None); }
        catch { /* bağlantı kapandıysa yazılacak yer yok */ }
    }

    private Guid? GetUserId()
    {
        var claim = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        return claim != null && Guid.TryParse(claim, out var id) ? id : null;
    }

    private static async Task WriteChunkAsync(System.IO.Pipelines.PipeWriter writer, AiChunk chunk, CancellationToken ct)
    {
        var json = JsonSerializer.Serialize(chunk, JsonOptions);
        var bytes = Encoding.UTF8.GetBytes(json + "\n");
        await writer.WriteAsync(bytes, ct);
        await writer.FlushAsync(ct);
    }

    private async Task WriteJsonAsync(object payload, CancellationToken ct)
    {
        Response.ContentType = "application/json";
        var json = JsonSerializer.Serialize(payload, JsonOptions);
        await Response.BodyWriter.WriteAsync(Encoding.UTF8.GetBytes(json), ct);
        await Response.BodyWriter.FlushAsync(ct);
    }
}

/// <remarks>
/// <c>Message</c> nullable: yalnız ekran görüntüsü gönderilen turda boş olabilir ([ApiController] non-nullable
/// string'e örtük [Required] uygular). "Metin ve görsel ikisi de boş" kuralı elle kontrol edilir.
/// </remarks>
public record AssistantRequest(
    string? Xslt,
    string? Xml,
    string? XmlSelection,
    List<AssistantMessageDto>? History,
    string? Message,
    string? XsltSelection = null,
    int? XsltCursorLine = null,
    List<AssistantImageDto>? Images = null,
    bool Retry = false
);

/// <param name="ImageCount">Geçmiş mesaja eklenmiş görsel sayısı (görseller yeniden gönderilmez).</param>
/// <param name="Lines">Asistanın o mesajda önerdiği değişikliğin şablondaki güncel satırları.</param>
/// <param name="Applied">Kullanıcı o değişikliği uyguladı mı.</param>
public record AssistantMessageDto(string Role, string? Content, int ImageCount = 0, List<int>? Lines = null, bool Applied = false);

/// <param name="Data">Base64, <c>data:</c> öneki olmadan.</param>
public record AssistantImageDto(string? MimeType, string? Data);
public record RefactorSelectionRequest(string? Xslt, string Selection, string? Goal);

public record AiFeedbackRequest(
    string Rating,
    string UserMessage,
    string AssistantAnswer,
    bool Applied = false
);

public record AiFeedbackUpdateRequest(string Rating, bool Applied);
