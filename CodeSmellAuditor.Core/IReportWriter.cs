namespace CodeSmellAuditor.Core;

/// <summary>
/// Persists audit reports and their summary sidecars.
/// </summary>
public interface IReportWriter
{
    /// <summary>
    /// Saves the report and its sidecar without replacing an earlier report, and returns the report path.
    /// </summary>
    Task<string> WriteAsync(ReportDocument document);
}
