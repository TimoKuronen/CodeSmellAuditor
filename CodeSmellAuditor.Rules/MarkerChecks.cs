using System.Text.RegularExpressions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace CodeSmellAuditor.Rules;

/// <summary>
/// Checks over comments and work-in-progress leftovers: unresolved markers, disabled code blocks,
/// not-implemented stubs, and runs of commented-out code.
/// </summary>
internal static class MarkerChecks
{
    private static readonly Regex WipComment = new(@"\b(TODO|FIXME|HACK|TEMP|WIP)\b", RegexOptions.Compiled);
    private static readonly Regex FalseCondition = new(@"^false\b", RegexOptions.Compiled);

    public static IEnumerable<PreCheckHit> CheckWipMarkers(SourceView view)
    {
        HashSet<int> disabledBlocks = LinesOf(view, DisabledBlockDirectives);
        HashSet<int> stubs = LinesOf(view, StubTokens);

        foreach (LineInfo line in view.Lines)
        {
            Match marker = WipComment.Match(line.Comment);
            if (marker.Success)
            {
                yield return new PreCheckHit(
                    line.Number,
                    PreCheckNames.WipMarker,
                    $"Unresolved {marker.Value} marker; resolve it or track it outside the code.",
                    line.Raw.Trim());
            }

            if (disabledBlocks.Contains(line.Number))
            {
                yield return new PreCheckHit(line.Number, PreCheckNames.WipMarker, "Disabled code block (#if false).", line.Raw.Trim());
            }

            if (stubs.Contains(line.Number))
            {
                yield return new PreCheckHit(line.Number, PreCheckNames.WipMarker, "NotImplementedException stub.", line.Raw.Trim());
            }
        }
    }

    public static IEnumerable<PreCheckHit> CheckCommentedOutCode(SourceView view)
    {
        int groupStart = 0;
        int groupLength = 0;

        foreach (LineInfo line in view.Lines.Append(new LineInfo(0, string.Empty, string.Empty, false, true)))
        {
            if (IsCommentedOutCode(line))
            {
                if (groupLength == 0)
                {
                    groupStart = line.Number;
                }

                groupLength++;
                continue;
            }

            if (groupLength >= CommentedCodeConvention.MinimumRunLength)
            {
                yield return new PreCheckHit(
                    groupStart,
                    PreCheckNames.CommentedOutCode,
                    $"{groupLength} consecutive lines of commented-out code; delete them.",
                    view.Evidence(groupStart));
            }

            groupLength = 0;
        }
    }

    private static bool IsCommentedOutCode(LineInfo line) =>
        !line.IsDocComment
        && !line.HasCode
        && CommentedCodeConvention.LooksLikeCode(line.Comment);

    private static IEnumerable<int> DisabledBlockDirectives(SourceView view, SyntaxTree tree) =>
        tree.GetRoot()
            .DescendantTrivia(descendIntoTrivia: true)
            .Where(trivia => trivia.IsKind(SyntaxKind.IfDirectiveTrivia))
            .Where(trivia => FalseCondition.IsMatch(((IfDirectiveTriviaSyntax)trivia.GetStructure()!).Condition.ToString().Trim()))
            .Select(trivia => view.LineOf(trivia.SpanStart));

    private static IEnumerable<int> StubTokens(SourceView view, SyntaxTree tree) =>
        tree.GetRoot()
            .DescendantTokens()
            .Where(token => token.IsKind(SyntaxKind.IdentifierToken) && token.ValueText == "NotImplementedException")
            .Select(view.LineOf);

    private static HashSet<int> LinesOf(SourceView view, Func<SourceView, SyntaxTree, IEnumerable<int>> select) =>
        view.Trees.SelectMany(tree => select(view, tree)).ToHashSet();
}
