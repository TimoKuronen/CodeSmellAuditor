using System.Text.RegularExpressions;

namespace CodeSmellAuditor.Rules;

/// <summary>
/// Region rule: the default is no regions; the only names allowed are the fixed structural ones.
/// </summary>
public static class RegionConvention
{
    private static readonly Regex RegionLine = new(@"^\s*#\s*region\b(?<name>.*)$", RegexOptions.Compiled);

    private static readonly HashSet<string> StructuredNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "Serialized Fields", "Lifecycle", "Public API", "Private Helpers"
    };

    /// <summary>
    /// The trimmed name after <c>#region</c> on a source line; empty when the line has no name.
    /// </summary>
    public static string NameOf(string sourceLine)
    {
        Match match = RegionLine.Match(sourceLine);
        return match.Success ? match.Groups["name"].Value.Trim() : string.Empty;
    }

    public static bool IsStructured(string name) => StructuredNames.Contains(name);
}
