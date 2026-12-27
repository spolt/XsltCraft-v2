namespace XsltCraft.Infrastructure.Ai;

/// <summary>Admin panelinden yönetilen AI runtime bayraklarının DB anahtarları (FeatureFlag.Key).</summary>
public static class AiFlagKeys
{
    public const string PreferredProvider = "ai.preferred_provider";
    public const string VisionEnabled = "ai.vision_enabled";
    public const string VisionGeminiFallback = "ai.vision_gemini_fallback";
}
