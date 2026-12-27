namespace XsltCraft.Application.Ai.Assistant;

/// <summary>Sohbetteki önceki mesaj.</summary>
/// <param name="ImageCount">Mesaja eklenmiş görsel sayısı; görseller yeniden gönderilmez, yalnız varlığı bildirilir.</param>
/// <param name="Lines">Asistan mesajındaki değişikliğin şablondaki güncel satırları.</param>
/// <param name="Applied">Kullanıcı o değişikliği uyguladı mı.</param>
public sealed record AssistantMessage(bool FromUser, string Content, int ImageCount = 0, IReadOnlyList<int>? Lines = null, bool Applied = false);

/// <summary>Kullanıcının bir sorusu ve o anki editör durumu.</summary>
public sealed record AssistantTurn
{
    private const int MaxQuestionChars = 8_000;
    private const int MaxHistoryMessages = 6;
    private const int MaxHistoryChars = 1_200;
    private const int MaxHistoryLines = 12;
    private const int MaxXmlSelectionChars = 8_000;

    public required Guid UserId { get; init; }
    public string Question { get; init; } = string.Empty;
    public string? Xslt { get; init; }
    public string? XsltSelection { get; init; }
    /// <summary>XSLT editöründe imlecin satırı (1 tabanlı).</summary>
    public int? XsltCursorLine { get; init; }
    public string? Xml { get; init; }
    public string? XmlSelection { get; init; }
    public IReadOnlyList<AssistantMessage> History { get; init; } = [];
    public IReadOnlyList<AiImageInput> Images { get; init; } = [];
    /// <summary>Kullanıcı aynı isteğin cevabını beğenmedi; güçlü modelle ve farklı yaklaşımla denenir.</summary>
    public bool Retry { get; init; }

    /// <summary>İstemciden sınırsız gelebilen alanların kullanılan kısmı; uzun metin yer bulma süresini de uzatırdı.</summary>
    internal AssistantTurn Bounded() => this with
    {
        Question = Clip(Question, MaxQuestionChars),
        XmlSelection = XmlSelection is { } xml ? Clip(xml, MaxXmlSelectionChars) : null,
        XsltCursorLine = XsltCursorLine is > 0 ? XsltCursorLine : null,
        History =
        [
            .. History.TakeLast(MaxHistoryMessages).SkipWhile(m => !m.FromUser).Select(m => m with
            {
                Content = Clip(m.Content, MaxHistoryChars),
                Lines = m.Lines?.Where(l => l > 0).Take(MaxHistoryLines).ToList(),
            }),
        ],
    };

    private static string Clip(string s, int max) => s.Length <= max ? s : s[..max] + "…";
}
