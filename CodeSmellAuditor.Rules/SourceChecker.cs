namespace CodeSmellAuditor.Rules;

/// <summary>
/// Exact, model-free checks for rules that can be decided from the syntax tree alone: one primary
/// type per file, file name matching the primary type, unresolved work markers and stubs, blocks of
/// commented-out code, static mutable fields, private field naming, constructor size, enum-only
/// files, empty catch blocks, hidden dependency lookups, non-ASCII comments, and regions.
/// </summary>
public static class SourceChecker
{
    /// <summary>
    /// Runs every check and returns the hits ordered by line, then check name.
    /// </summary>
    public static IReadOnlyList<PreCheckHit> Run(string filePath, string content, string? stackName = null)
    {
        SourceView view = SourceView.Parse(content);

        IEnumerable<PreCheckHit> hits = StructureChecks.CheckTopLevelTypes(filePath, view)
            .Concat(MarkerChecks.CheckWipMarkers(view))
            .Concat(MarkerChecks.CheckCommentedOutCode(view))
            .Concat(DeclarationChecks.Run(view))
            .Concat(PatternChecks.Run(view, stackName));

        return hits
            .OrderBy(hit => hit.Line)
            .ThenBy(hit => hit.Check, StringComparer.Ordinal)
            .ToList();
    }
}
