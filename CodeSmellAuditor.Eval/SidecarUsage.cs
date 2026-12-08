namespace CodeSmellAuditor.Eval;

/// <summary>
/// Token usage as recorded in the summary sidecar.
/// </summary>
public sealed record SidecarUsage(
    int PromptTokens,
    int OutputTokens,
    int PromptChars,
    int NumCtx,
    double CharsPerToken,
    int ContextHeadroomTokens);
