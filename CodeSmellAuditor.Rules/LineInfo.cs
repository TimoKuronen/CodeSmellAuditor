namespace CodeSmellAuditor.Rules;

/// <summary>
/// What one source line holds: its text, the comment text on it, and whether it carries code.
/// </summary>
internal sealed record LineInfo(int Number, string Raw, string Comment, bool IsDocComment, bool HasCode);
