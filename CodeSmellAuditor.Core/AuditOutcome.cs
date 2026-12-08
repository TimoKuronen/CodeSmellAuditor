namespace CodeSmellAuditor.Core;

/// <summary>
/// Result of an audit attempt: model verdict or tool/wiring failure.
/// </summary>
public enum AuditOutcome
{
    Passed,
    ReviewRequired,
    Failed
}
