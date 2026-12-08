namespace CodeSmellAuditor.Core;

/// <summary>
/// One rule pack: its file name, which findings cite, and the guideline text sent to the model.
/// </summary>
public sealed record AuditRule(string Name, string PromptGuideline);
