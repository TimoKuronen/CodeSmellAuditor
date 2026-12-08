using System.Globalization;
using System.Text;

namespace CodeSmellAuditor.Core;

/// <summary>
/// Prompt assembly and input budget for single-file audits.
/// </summary>
public static class AuditPromptBuilder
{
    /// <summary>
    /// Report section whose findings are checked against the source.
    /// </summary>
    public const string FindingsHeading = "## Top Findings";

    private const string GroundingRules = """
        Grounding rules:
        - Only report a finding if a concrete symbol, member, or pattern for it is visible in the provided source text.
        - Do not assume frameworks, infrastructure, or patterns not referenced in the source (Unity types, UniTask, ScriptableObject, DI containers, service locators) unless the source actually names them.
        - A single file may be one part of a larger system already wired elsewhere; claims that depend on code you cannot see (for example "no DI" or "unclear composition") belong under Missing Context as an open question, never under Top Findings as an asserted violation.
        - Each Top Findings bullet must name the exact method, property, or field it concerns.
        """;

    private const string OutputTemplate = """
        Output ONLY the final report in this exact format. No analysis traces, no reasoning, no preamble.

        # Audit Report: {filename}

        Status: COMPLIANT
        Score: 85

        ## Top Findings
        - [F1] Line: 42 | Rule: 10-csharp-style.mdc | Fix: mechanical
          Evidence: `one line copied exactly from the source`
          Issue: One sentence naming the exact method, property, or field.
        - (max 5 findings in this shape; write "- None" when there are no findings)

        ## Missing Context
        - (max 3 bullets, one line each)

        ## Recommended Next Step
        One sentence.

        Contract rules:
        - The Status line must appear exactly once and use EXACTLY one of: COMPLIANT or REVIEW REQUIRED (nothing else on that line after Status:).
        - The Score line must appear exactly once as an integer from 0 to 100.
        - Score is a rough qualitative signal for this run only, not a regression metric; do not imply meaningful change between runs from a small Score delta; base Score primarily on the count and severity of this run's own Top Findings.
        - Emit Status, Score, and Top Findings first. If the output budget is tight, omit Missing Context and/or Recommended Next Step rather than truncating or omitting Status.
        - Every Top Findings entry needs an Evidence line that copies one line of the source character for character: a full statement, declaration, or signature, never a lone brace or keyword. Findings whose Evidence is not found in the source are discarded automatically.
        - Fix is mechanical when the change is local and rule-driven (naming, formatting, comment wording, moving a type to its own file); otherwise judgment.
        """;

    public static string BuildSystemPrompt(IEnumerable<AuditRule> rules)
    {
        var builder = new StringBuilder();
        builder.AppendLine("You are an automated C# static analysis auditor.");
        builder.AppendLine("Evaluate the target source code against these governance rules:");
        builder.AppendLine();

        foreach (AuditRule rule in rules)
        {
            builder.AppendLine(CultureInfo.InvariantCulture, $"[RULE: {rule.Name}]");
            builder.AppendLine(rule.PromptGuideline);
            builder.AppendLine();
        }

        builder.AppendLine(GroundingRules);
        builder.AppendLine();
        builder.AppendLine(OutputTemplate);
        return builder.ToString();
    }

    public static string BuildUserPrompt(SourceFile file)
    {
        string fileName = Path.GetFileName(file.FilePath);
        return $"Target File: {fileName}\n\nSource Code:\n```csharp\n{file.Content}\n```";
    }

    public static void ValidateBudget(string systemPrompt, string userPrompt, AuditConfiguration config)
    {
        int totalChars = systemPrompt.Length + userPrompt.Length;
        if (totalChars > config.MaxInputCharacters)
        {
            throw new InvalidOperationException(
                $"Audit input exceeds character budget ({totalChars} / {config.MaxInputCharacters}). " +
                "Use a smaller target file or fewer rules.");
        }
    }
}
