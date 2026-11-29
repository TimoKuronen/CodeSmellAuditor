using System.Text.RegularExpressions;

namespace CodeSmellAuditor.Fix;

/// <summary>
/// Commented-out code rule matching the pre-check: a run of comment-only lines whose text ends a
/// statement, is a lone brace, or starts an else branch.
/// </summary>
public static class CommentedCodeConvention
{
    public const int MinimumRunLength = 2;

    private static readonly Regex ElseLine = new(@"^\}?\s*else\b", RegexOptions.Compiled);

    /// <param name="commentText">The text of one comment line without its comment delimiters.</param>
    public static bool LooksLikeCode(string commentText)
    {
        string text = commentText.Trim();
        return text.Length > 0
               && (text.EndsWith(';') || text == "{" || text == "}" || ElseLine.IsMatch(text));
    }
}
