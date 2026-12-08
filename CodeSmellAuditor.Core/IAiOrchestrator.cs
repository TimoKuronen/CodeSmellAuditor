namespace CodeSmellAuditor.Core;

/// <summary>
/// Runs one audit against an AI backend. Backend failures come back as a report with a
/// <see cref="AuditOutcome.Failed"/> outcome; only cancellation throws.
/// </summary>
public interface IAiOrchestrator
{
    Task<AuditReport> AnalyzeCodeAsync(
        SourceFile file,
        IEnumerable<AuditRule> rules,
        Action<string> onTokenReceived,
        CancellationToken cancellationToken = default);

    Task<AuditReport> AnalyzeSystemAsync(
        IReadOnlyList<SourceFile> files,
        string? manifestText,
        IEnumerable<AuditRule> rules,
        Action<string> onTokenReceived,
        CancellationToken cancellationToken = default);
}
