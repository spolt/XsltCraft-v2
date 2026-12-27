using System.Net;
using System.Runtime.CompilerServices;
using System.Text;

using Microsoft.Extensions.Logging;

using XsltCraft.Application.Ai.Chat;

namespace XsltCraft.Infrastructure.Ai;

/// <param name="Code">Hata kodu öneki ("gemini", "ollama").</param>
/// <param name="Name">Kullanıcıya gösterilen ad.</param>
/// <param name="FirstLine">Yanıt başlıkları ve ilk satır için toplam süre.</param>
/// <param name="Describe">HTTP hatasını kullanıcıya gösterilebilir hataya çevirir.</param>
internal sealed record AiReplySource(string Code, string Name, TimeSpan FirstLine, Func<HttpStatusCode, string, AiProviderException> Describe);

/// <summary>
/// Satır satır akan sağlayıcı cevabı. Süre aşımı, bağlantı ve HTTP hataları <see cref="AiProviderException"/> olur;
/// sağlayıcının ham hata gövdesi yalnız günlüğe (kısaltılmış) yazılır, kullanıcıya gitmez.
/// </summary>
internal static class AiReplyLines
{
    /// <summary>Akış başladıktan sonra iki satır arasında beklenecek en uzun süre.</summary>
    private static readonly TimeSpan Idle = TimeSpan.FromSeconds(60);
    private const int LoggedBodyChars = 500;

    public static async IAsyncEnumerable<string> ReadAsync(
        HttpClient client, HttpRequestMessage request, AiReplySource source, ILogger logger, [EnumeratorCancellation] CancellationToken ct)
    {
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(ct);
        deadline.CancelAfter(source.FirstLine);

        using var response = await GuardAsync(() => client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, deadline.Token), source, started: false, ct);
        if (!response.IsSuccessStatusCode)
        {
            var body = await GuardAsync(() => response.Content.ReadAsStringAsync(deadline.Token), source, started: false, ct);
            logger.LogWarning("AI sağlayıcı hatası {Provider} HTTP {Status}: {Body}", source.Code, (int)response.StatusCode, body.Length <= LoggedBodyChars ? body : body[..LoggedBodyChars]);
            throw source.Describe(response.StatusCode, body);
        }

        await using var stream = await response.Content.ReadAsStreamAsync(ct);
        using var reader = new StreamReader(stream, Encoding.UTF8);
        var started = false;
        while (await GuardAsync(() => reader.ReadLineAsync(deadline.Token).AsTask(), source, started, ct) is { } line)
        {
            if (line.Length == 0) continue;
            started = true;
            yield return line;
            deadline.CancelAfter(Idle);
        }
    }

    private static async Task<T> GuardAsync<T>(Func<Task<T>> step, AiReplySource source, bool started, CancellationToken ct)
    {
        try
        {
            return await step();
        }
        catch (OperationCanceledException ex) when (!ct.IsCancellationRequested)
        {
            // SocketsHttpHandler.ConnectTimeout dolduğunda iç hata TimeoutException'dır.
            if (ex.InnerException is TimeoutException) throw Unreachable(source, ex);
            throw started
                ? Stalled(source, ex)
                : new AiProviderException($"{source.Code}_first_token_timeout", $"{source.Name} zamanında cevap vermedi.", inner: ex);
        }
        catch (Exception ex) when (ex is HttpRequestException or IOException)
        {
            throw started ? Stalled(source, ex) : Unreachable(source, ex);
        }
    }

    private static AiProviderException Stalled(AiReplySource source, Exception ex) =>
        new($"{source.Code}_stalled", $"{source.Name} cevabı yarıda kesildi.", transient: true, inner: ex);

    private static AiProviderException Unreachable(AiReplySource source, Exception ex) =>
        new($"{source.Code}_unavailable", $"{source.Name} şu an ulaşılamıyor.", providerDown: true, inner: ex);
}
