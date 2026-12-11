using CodeSmellAuditor.Core;

namespace CodeSmellAuditor.Infrastructure;

/// <summary>
/// Request body of the Ollama <c>/api/chat</c> endpoint.
/// </summary>
public sealed class OllamaChatRequest
{
    public string Model { get; set; } = string.Empty;
    public bool Stream { get; set; }
    public bool Think { get; set; }
    public List<OllamaMessage> Messages { get; set; } = new();
    public Dictionary<string, object>? Options { get; set; }
}
