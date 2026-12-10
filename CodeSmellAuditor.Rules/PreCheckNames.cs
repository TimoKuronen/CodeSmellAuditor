namespace CodeSmellAuditor.Rules;

/// <summary>
/// Names of the deterministic checks, shared by the pre-checks and the fixers that resolve them.
/// </summary>
public static class PreCheckNames
{
    public const string MultipleTopLevelTypes = "multiple-top-level-types";
    public const string FileNameMismatch = "file-name-mismatch";
    public const string WipMarker = "wip-marker";
    public const string CommentedOutCode = "commented-out-code";
    public const string StaticMutableField = "static-mutable-field";
    public const string PrivateFieldNaming = "private-field-naming";
    public const string ConstructorTooLarge = "constructor-too-large";
    public const string EnumOnlyFile = "enum-only-file";
    public const string EmptyCatch = "empty-catch";
    public const string HiddenDependencyLookup = "hidden-dependency-lookup";
    public const string NonAsciiComment = "non-ascii-comment";
    public const string RegionBlock = "region-block";
}
