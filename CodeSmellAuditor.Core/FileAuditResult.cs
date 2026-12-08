namespace CodeSmellAuditor.Core;

/// <summary>
/// Final result of one audit. The report path is empty when the audit failed.
/// </summary>
/// <param name="FailureReason">One-line cause when <paramref name="Outcome"/> is Failed (no report is saved then).</param>
public sealed record FileAuditResult(string FileName, string ReportPath, AuditOutcome Outcome, string? FailureReason = null)
{
    public bool HasPassed => Outcome == AuditOutcome.Passed;
}
