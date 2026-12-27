using System.Text.Json.Serialization;

namespace XsltCraft.Application.Ai;

/// <summary>Cevabın dayandığı şablon satırları (uçlar dahil).</summary>
public sealed record AiContextLines(int Start, int End, string Label);

/// <summary>Gönderilen şablondaki [Start, Start+OldText.Length) aralığının yerine geçecek metin (UTF-16 konumu).</summary>
public sealed record AiEdit(int Start, int StartLine, int EndLine, string OldText, string NewText);

/// <summary>Düzenlemelerin uygulanmış hâli derlendi mi. <c>skipped</c>: motor meşguldü, denetlenemedi.</summary>
public static class AiEditCheck
{
    public const string Compiled = "compiled";
    public const string Failed = "failed";
    public const string Skipped = "skipped";
}

/// <summary>İşletim günlüğü için sayılar; istemciye gitmez, içerik taşımaz.</summary>
public sealed record AiRunStats(int Calls, int InputTokens, int OutputTokens, int Edits, string? Verified, double Confidence, IReadOnlyList<string> Failures);

/// <summary>
/// İstemciye giden NDJSON satırı. <c>delta</c> metne eklenir, <c>text</c> metnin yerine geçer (düzeltme turu),
/// <c>status</c> geçici ilerleme yazısıdır, <c>notice</c> kalıcı kısa uyarıdır, <c>context</c> incelenen satırlar,
/// <c>edits</c> uygulanabilir değişiklik; akış <c>done</c> ya da <c>error</c> ile biter.
/// </summary>
public sealed record AiChunk
{
    public required string Type { get; init; }
    public string? Text { get; init; }
    public string? Provider { get; init; }
    public string? Model { get; init; }
    public long? Ms { get; init; }
    public string? Code { get; init; }
    public string? Message { get; init; }
    public IReadOnlyList<AiContextLines>? Lines { get; init; }
    public IReadOnlyList<AiEdit>? Edits { get; init; }
    public string? Verified { get; init; }
    public IReadOnlyList<string>? Warnings { get; init; }

    [JsonIgnore]
    public AiRunStats? Stats { get; init; }

    public static AiChunk Delta(string text) => new() { Type = "delta", Text = text };
    public static AiChunk FullText(string text) => new() { Type = "text", Text = text };
    public static AiChunk Status(string text) => new() { Type = "status", Text = text };
    public static AiChunk Notice(string text) => new() { Type = "notice", Text = text };
    public static AiChunk Error(string code, string message) => new() { Type = "error", Code = code, Message = message };
}
