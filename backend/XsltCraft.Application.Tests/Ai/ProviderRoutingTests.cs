using XsltCraft.Application.Ai.Chat;

namespace XsltCraft.Application.Tests.Ai;

public class ProviderRoutingTests
{
    [Theory]
    [InlineData("auto", "gemini,ollama")]
    [InlineData("gemini", "gemini,ollama")]
    [InlineData("bilinmeyen", "gemini,ollama")]
    [InlineData(null, "gemini,ollama")]
    [InlineData("ollama", "ollama,gemini")]
    public void Order_FollowsPreference(string? preferred, string expected)
        => Assert.Equal(expected, string.Join(',', ProviderRouting.Order(preferred)));

    [Theory]
    // auto / gemini / bilinmeyen: Gemini önce, yerel vision yedek
    [InlineData("auto", true, true, false, "gemini,ollama")]
    [InlineData("auto", false, true, false, "gemini")]
    [InlineData("auto", true, false, false, "ollama")]
    [InlineData("auto", false, false, true, "")]
    [InlineData("gemini", true, true, false, "gemini,ollama")]
    [InlineData("bilinmeyen", true, true, true, "gemini,ollama")]
    // ollama: yerel önce; Gemini yalnız istisna (fallback) açıksa
    [InlineData("ollama", true, true, true, "ollama,gemini")]
    [InlineData("ollama", true, true, false, "ollama")]
    [InlineData("ollama", false, true, true, "gemini")]       // yerel model yok, istisna açık → Gemini
    [InlineData("ollama", false, true, false, "")]            // katı yerel, model yok → kullanılamaz
    [InlineData("ollama", false, false, true, "")]
    public void ResolveVision_Matrix(string preferred, bool ollamaVision, bool geminiVision, bool geminiFallback, string expected)
    {
        var result = ProviderRouting.ResolveVision(preferred, ollamaVision, geminiVision, geminiFallback);
        Assert.Equal(expected, string.Join(',', result));
    }
}
