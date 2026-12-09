namespace CodeSmellAuditor.Rules;

/// <summary>
/// One pre-check result before it is numbered: a 1-based line, the check name, the message and
/// the trimmed source line it points at.
/// </summary>
public sealed record PreCheckHit(int Line, string Check, string Message, string? Evidence);
