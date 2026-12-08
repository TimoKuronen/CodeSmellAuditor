namespace CodeSmellAuditor.Core;

/// <summary>
/// Results of all audits in one run and the process exit code they map to.
/// </summary>
public sealed record AuditRunResult(IReadOnlyList<FileAuditResult> FileResults)
{
    public bool AllPassed => FileResults.Count > 0 && FileResults.All(result => result.HasPassed);

    /// <summary>
    /// Process exit code: 0 passed, 1 review required, 2 tool/wiring failure.
    /// Empty runs exit 1 (nothing to pass). Any Failed dominates over ReviewRequired.
    /// </summary>
    public int ExitCode
    {
        get
        {
            if (FileResults.Count == 0)
            {
                return 1;
            }

            if (FileResults.Any(result => result.Outcome == AuditOutcome.Failed))
            {
                return 2;
            }

            if (FileResults.Any(result => result.Outcome == AuditOutcome.ReviewRequired))
            {
                return 1;
            }

            return 0;
        }
    }
}
