namespace CodeSmellAuditor.Fix;

/// <summary>
/// The planned outcome for one file. Error names every fixer whose result was rejected, or why the file
/// could not be read; the content holds the accepted fixes only.
/// </summary>
public sealed record FileFix(
    LoadedSource Source,
    string FixedContent,
    IReadOnlyList<FixChange> Changes,
    IReadOnlyList<FixSkip> Skips,
    string? Error = null)
{
    public bool HasChanges => Changes.Count > 0;
}
