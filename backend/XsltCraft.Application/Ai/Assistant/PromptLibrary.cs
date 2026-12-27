namespace XsltCraft.Application.Ai.Assistant;

/// <summary>Derlemeye gömülü sistem prompt'ları (<c>Prompts/Core/*.md</c>).</summary>
internal static class PromptLibrary
{
    private static readonly Lazy<string> _assistant = new(() => Load("Assistant"));
    private static readonly Lazy<string> _vision = new(() => Load("Vision"));
    private static readonly Lazy<string> _refactor = new(() => Load("Refactor"));

    public static string Assistant => _assistant.Value;
    public static string Vision => _vision.Value;
    public static string Refactor => _refactor.Value;

    private static string Load(string name)
    {
        var assembly = typeof(PromptLibrary).Assembly;
        var resource = $"{assembly.GetName().Name}.Prompts.Core.{name}.md";
        using var stream = assembly.GetManifestResourceStream(resource) ?? throw new InvalidOperationException($"Gömülü prompt bulunamadı: {resource}");
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd().ReplaceLineEndings("\n").Trim();
    }
}
