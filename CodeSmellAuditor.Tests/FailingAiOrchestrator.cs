using CodeSmellAuditor.Core;

namespace CodeSmellAuditor.Tests;

/// <summary>
/// Model whose every request ends in a tool failure.
/// </summary>
internal sealed class FailingAiOrchestrator : IAiOrchestrator
{
    private const string Failure = "# Local Engine Failure\n\nUnavailable";

    public Task<AuditReport> AnalyzeCodeAsync(
        SourceFile file,
        IEnumerable<AuditRule> rules,
        Action<string> onTokenReceived,
        CancellationToken cancellationToken = default) =>
        Task.FromResult(AuditReport.ToolFailure(file.FilePath, Failure));

    public Task<AuditReport> AnalyzeSystemAsync(
        IReadOnlyList<SourceFile> files,
        string? manifestText,
        IEnumerable<AuditRule> rules,
        Action<string> onTokenReceived,
        CancellationToken cancellationToken = default) =>
        Task.FromResult(AuditReport.ToolFailure(SystemAuditIdentity.ReportBaseName, Failure));
}
