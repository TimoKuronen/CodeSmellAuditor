namespace CodeSmellAuditor.Fix;

/// <summary>
/// Role of a line in a diff.
/// </summary>
public enum DiffKind
{
    Context,
    Removed,
    Added,
    Gap
}
