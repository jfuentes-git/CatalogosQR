namespace CatalogosQR.Application.Support;

/// <summary>
/// Abstracción reservada para la futura integración de un proveedor LLM (RAG) en el agente de soporte.
/// No incorpora proveedores externos hasta aprobación explícita del proyecto.
/// </summary>
public interface IChatClient
{
    Task<ChatCompletionResult> CompleteAsync(ChatCompletionRequest request, CancellationToken ct);
}

public sealed record ChatMessageItem(string Role, string Content);

public sealed record ChatCompletionRequest(
    string SystemPrompt,
    IReadOnlyList<ChatMessageItem> Messages,
    int MaxOutputTokens = 512,
    double Temperature = 0.2
);

public sealed record ChatCompletionResult(
    string Content,
    string Provider,
    string Model
);

public sealed record SupportCitation(string ArticleId, string ModuleLabel, string Title, string? Route);

public sealed record SupportAssistantResponse(
    string Answer,
    bool ResolvedFromDocs,
    bool SuggestHumanEscalation,
    IReadOnlyList<SupportCitation> Citations
);

public interface ISupportAssistantService
{
    Task<SupportAssistantResponse> AskAsync(string question, IReadOnlyList<string> allowedModuleCodes, bool isOwner, CancellationToken ct, bool isPlatformAdmin = false);
}
