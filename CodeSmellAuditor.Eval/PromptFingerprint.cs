using CodeSmellAuditor.Core;

namespace CodeSmellAuditor.Eval;

/// <summary>
/// The prompt text the builders produce for a fixed rule set and fixed sources, so the prompt hash
/// changes when the prompt changes and not when the builder code is reorganized.
/// </summary>
public static class PromptFingerprint
{
    private static readonly AuditRule[] FixedRules =
    [
        new("fingerprint-a.mdc", "First fixed guideline."),
        new("fingerprint-b.mdc", "Second fixed guideline.")
    ];

    private static readonly SourceFile[] FixedSources =
    [
        new("First.cs", "class First { }"),
        new("Second.cs", "class Second { }")
    ];

    public static string Compute() => ContentHasher.HashText(
        AuditPromptBuilder.BuildSystemPrompt(FixedRules),
        AuditPromptBuilder.BuildUserPrompt(FixedSources[0]),
        SystemAuditPromptBuilder.BuildSystemPrompt(FixedRules),
        SystemAuditPromptBuilder.BuildUserPrompt(FixedSources, "Fixed manifest text."));
}
