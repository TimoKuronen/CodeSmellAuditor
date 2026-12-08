namespace CodeSmellAuditor.Core;

/// <summary>
/// What the AI backend returned for one audit, before its findings are checked against the source.
/// </summary>
public sealed record AuditReport(
    string FilePath,
    string MarkdownCritique,
    AuditOutcome Outcome,
    bool Truncated = false,
    AuditTokenUsage? Usage = null)
{
    public bool HasPassed => Outcome == AuditOutcome.Passed;

    public static AuditReport FromParsedStatus(
        string filePath,
        string markdownCritique,
        bool truncated = false,
        AuditTokenUsage? usage = null)
    {
        bool passed = !truncated && AuditReportParser.ParsePassStatus(markdownCritique);
        return new AuditReport(
            filePath,
            markdownCritique,
            passed ? AuditOutcome.Passed : AuditOutcome.ReviewRequired,
            truncated,
            usage);
    }

    public static AuditReport ToolFailure(string filePath, string markdownCritique) =>
        new(filePath, markdownCritique, AuditOutcome.Failed);
}
