namespace CodeSmellAuditor.Core;

/// <summary>
/// What the AI backend returned for one audit. The verdict is decided later, when the findings are
/// checked against the source.
/// </summary>
/// <param name="IsFailure">The backend gave no usable report; the critique then holds the reason.</param>
public sealed record AuditReport(
    string FilePath,
    string MarkdownCritique,
    bool IsFailure = false,
    bool Truncated = false,
    AuditTokenUsage? Usage = null)
{
    public static AuditReport ToolFailure(string filePath, string markdownCritique) =>
        new(filePath, markdownCritique, IsFailure: true);
}
