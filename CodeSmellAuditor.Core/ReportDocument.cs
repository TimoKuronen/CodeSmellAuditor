namespace CodeSmellAuditor.Core;

/// <summary>
/// A finished audit ready to be saved.
/// </summary>
/// <param name="Directory">Folder the report is written to.</param>
/// <param name="BaseFileName">File name the report name is derived from.</param>
/// <param name="TargetLabel">The audited file or files, as named in the report header.</param>
/// <param name="Body">Markdown below the report header.</param>
/// <param name="BuildSummaryJson">Builds the sidecar from the final report file name.</param>
public sealed record ReportDocument(
    string Directory,
    string BaseFileName,
    string TargetLabel,
    string Body,
    Func<string, string> BuildSummaryJson);
