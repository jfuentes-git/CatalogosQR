namespace CatalogosQR.Infrastructure.Support;

public sealed class SupportAiOptions
{
    public const string SectionName = "SupportAi";

    public string? OpenAiApiKey { get; set; }
    public string OpenAiModel { get; set; } = "gpt-4o-mini";

    public string? AnthropicApiKey { get; set; }
    public string AnthropicModel { get; set; } = "claude-3-5-haiku-latest";

    public string? DocsPath { get; set; }
    public int TimeoutSeconds { get; set; } = 20;
}
