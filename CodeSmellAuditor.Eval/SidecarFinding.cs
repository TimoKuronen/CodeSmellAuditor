namespace CodeSmellAuditor.Eval;

/// <summary>
/// One model finding as recorded in the summary sidecar.
/// </summary>
public sealed record SidecarFinding(
    string Id,
    string? File,
    int? Line,
    string? Rule,
    bool Grounded,
    string Issue,
    string? Evidence);
