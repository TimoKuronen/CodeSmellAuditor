using CodeSmellAuditor.Core;

namespace CodeSmellAuditor.Infrastructure;

/// <summary>
/// One role-tagged message of an Ollama chat request.
/// </summary>
public sealed class OllamaMessage
{
    public string Role { get; set; } = string.Empty;
    public string Content { get; set; } = string.Empty;
}
