using CodeSmellAuditor.Rules;

namespace CodeSmellAuditor.Core;

/// <summary>
/// Runs the deterministic source checks and numbers their findings in report order.
/// </summary>
public static class SourcePreChecks
{
    public static IReadOnlyList<PreCheckFinding> Run(SourceFile file, string? stackName = null) =>
        SourceChecker.Run(file.FilePath, file.Content, stackName)
            .Select((hit, index) => new PreCheckFinding($"P{index + 1}", hit.Check, hit.Line, hit.Message, hit.Evidence))
            .ToList();
}
