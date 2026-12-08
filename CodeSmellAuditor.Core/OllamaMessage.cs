using System.Text.Json.Serialization;

namespace CodeSmellAuditor.Core;

/// <summary>
/// One role-tagged message of an Ollama chat request.
/// </summary>
public sealed class OllamaMessage
{
    public string Role { get; set; } = string.Empty;
    public string Content { get; set; } = string.Empty;

    [JsonPropertyName("thinking")]
    public string? Thinking { get; set; }
}
