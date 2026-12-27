namespace XsltCraft.Application.Ai;

/// <summary>
/// Doğrulanmış (magic-byte + boyut) ve kanonik base64'e çevrilmiş görsel. Sağlayıcılar base64 istediği
/// için byte yerine base64 taşınır (ikinci kodlama yok). Geçicidir: DB/storage/log'a yazılmaz.
/// </summary>
public record AiImageInput(string MimeType, string Base64, int Width, int Height, int ByteLength);
