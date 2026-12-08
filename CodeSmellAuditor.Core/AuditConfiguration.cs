namespace CodeSmellAuditor.Core;

/// <summary>
/// Model, context limits and server address for one audit. <paramref name="MaxInputCharacters"/> caps the
/// prompt so that it fits <paramref name="NumCtx"/> with room left for the reply.
/// </summary>
public sealed record AuditConfiguration(
    string ModelName = AuditConfiguration.DefaultModelName,
    int NumCtx = 8192,
    int NumPredict = 1200,
    int MaxInputCharacters = 24000,
    string OllamaBaseAddress = AuditConfiguration.DefaultOllamaBaseAddress)
{
    public const string DefaultModelName = "qwen3.5:9b";
    public const string DefaultOllamaBaseAddress = "http://localhost:11434";

    /// <summary>
    /// Larger local-model budget for multi-file system audits.
    /// </summary>
    public static AuditConfiguration ForSystemAudit(string modelName) => new(
        ModelName: modelName,
        NumCtx: 16384,
        NumPredict: 2000,
        MaxInputCharacters: 48000);
}
