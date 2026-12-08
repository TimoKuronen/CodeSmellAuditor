namespace CodeSmellAuditor.Eval;

/// <summary>
/// One deterministic finding as recorded in the summary sidecar.
/// </summary>
public sealed record SidecarPreCheck(string Id, string Check, int Line, string Message, string? Evidence);
