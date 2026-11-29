using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Text;

namespace CodeSmellAuditor.Fix;

/// <summary>
/// Removes runs of commented-out code lines. Only whole lines go. Runs inside a conditional
/// compilation block, inside a block comment, or next to an XML documentation comment are reported
/// as skipped instead of changed.
/// </summary>
public sealed class CommentedOutCodeFixer : IStyleFixer
{
    public const string Rule = "commented-out-code";

    private const string SkipSymbol = "commented-out code";

    private enum LineKind
    {
        Other,
        LineComment,
        BlockComment
    }

    public string RuleId => Rule;

    public Task<FixerOutput> FixAsync(FixInput input, CancellationToken cancellationToken)
    {
        SyntaxTree tree = CSharpSyntaxTree.ParseText(input.Content, cancellationToken: cancellationToken);
        SourceText text = tree.GetText(cancellationToken);
        SyntaxNode root = tree.GetRoot(cancellationToken);

        LineKind[] kinds = text.Lines.Select(line => Classify(root, line)).ToArray();
        HashSet<int> conditionalLines = FindConditionalLines(root, text);
        HashSet<int> documentationLines = FindDocumentationLines(root, text);

        var removed = new HashSet<int>();
        var changes = new List<FixChange>();
        var skips = new List<FixSkip>();

        int start = 0;
        while (start < kinds.Length)
        {
            if (kinds[start] == LineKind.Other)
            {
                start++;
                continue;
            }

            int end = start;
            while (end < kinds.Length && kinds[end] != LineKind.Other)
            {
                end++;
            }

            int length = end - start;
            if (length >= CommentedCodeConvention.MinimumRunLength)
            {
                IEnumerable<int> run = Enumerable.Range(start, length);
                string? reason = SkipReason(run, kinds, conditionalLines, documentationLines);
                if (reason is null)
                {
                    removed.UnionWith(run);
                    changes.Add(new FixChange(Rule, start + 1, $"removed {length} lines of commented-out code"));
                }
                else
                {
                    skips.Add(new FixSkip(Rule, start + 1, SkipSymbol, reason));
                }
            }

            start = end;
        }

        if (removed.Count == 0)
        {
            return Task.FromResult(FixerOutput.Unchanged(input.Content, skips));
        }

        return Task.FromResult(new FixerOutput(Rebuild(text, removed), changes, skips));
    }

    /// <summary>
    /// Kind of comment on a line that holds nothing but commented-out code.
    /// </summary>
    private static LineKind Classify(SyntaxNode root, TextLine line)
    {
        string raw = line.ToString();
        string trimmed = raw.Trim();
        if (trimmed.Length == 0)
        {
            return LineKind.Other;
        }

        int position = line.Start + raw.Length - raw.TrimStart().Length;
        SyntaxTrivia trivia = root.FindTrivia(position);

        // Text in an inactive conditional block is not parsed into comments.
        bool lineComment = trivia.IsKind(SyntaxKind.DisabledTextTrivia)
                           || (trivia.IsKind(SyntaxKind.SingleLineCommentTrivia) && trivia.SpanStart == position);
        if (lineComment)
        {
            return trimmed.StartsWith("//", StringComparison.Ordinal)
                   && !IsDocumentationLine(trimmed)
                   && CommentedCodeConvention.LooksLikeCode(trimmed[2..])
                ? LineKind.LineComment
                : LineKind.Other;
        }

        if (!trivia.IsKind(SyntaxKind.MultiLineCommentTrivia))
        {
            return LineKind.Other;
        }

        int segmentEnd = Math.Min(trivia.Span.End, line.End);
        if (!string.IsNullOrWhiteSpace(raw[(segmentEnd - line.Start)..]))
        {
            return LineKind.Other;
        }

        string comment = raw[(position - line.Start)..(segmentEnd - line.Start)];
        if (position == trivia.SpanStart)
        {
            comment = comment[2..];
        }

        if (segmentEnd == trivia.Span.End && comment.EndsWith("*/", StringComparison.Ordinal))
        {
            comment = comment[..^2];
        }

        return CommentedCodeConvention.LooksLikeCode(comment) ? LineKind.BlockComment : LineKind.Other;
    }

    private static string? SkipReason(
        IEnumerable<int> run,
        LineKind[] kinds,
        HashSet<int> conditionalLines,
        HashSet<int> documentationLines)
    {
        if (run.Any(conditionalLines.Contains))
        {
            return "the run is inside a conditional compilation block";
        }

        if (run.Any(i => kinds[i] == LineKind.BlockComment))
        {
            return "the run is part of a block comment";
        }

        if (documentationLines.Contains(run.First() - 1) || documentationLines.Contains(run.Last() + 1))
        {
            return "the run is next to an XML documentation comment";
        }

        return null;
    }

    private static HashSet<int> FindConditionalLines(SyntaxNode root, SourceText text)
    {
        var lines = new HashSet<int>();
        var openings = new Stack<int>();

        IEnumerable<SyntaxTrivia> directives = root
            .DescendantTrivia(descendIntoTrivia: true)
            .Where(t => t.IsKind(SyntaxKind.IfDirectiveTrivia) || t.IsKind(SyntaxKind.EndIfDirectiveTrivia))
            .OrderBy(t => t.SpanStart);

        foreach (SyntaxTrivia directive in directives)
        {
            int line = text.Lines.GetLineFromPosition(directive.SpanStart).LineNumber;
            if (directive.IsKind(SyntaxKind.IfDirectiveTrivia))
            {
                openings.Push(line);
            }
            else if (openings.Count > 0)
            {
                int opening = openings.Pop();
                lines.UnionWith(Enumerable.Range(opening, line - opening + 1));
            }
        }

        // A block without #endif runs to the end of the file.
        foreach (int opening in openings)
        {
            lines.UnionWith(Enumerable.Range(opening, text.Lines.Count - opening));
        }

        return lines;
    }

    private static HashSet<int> FindDocumentationLines(SyntaxNode root, SourceText text)
    {
        var lines = new HashSet<int>();

        foreach (TextLine line in text.Lines)
        {
            if (IsDocumentationLine(line.ToString().Trim()))
            {
                lines.Add(line.LineNumber);
            }
        }

        foreach (SyntaxTrivia trivia in root.DescendantTrivia().Where(t => t.IsKind(SyntaxKind.MultiLineDocumentationCommentTrivia)))
        {
            int first = text.Lines.GetLineFromPosition(trivia.SpanStart).LineNumber;
            int last = text.Lines.GetLineFromPosition(trivia.Span.End - 1).LineNumber;
            lines.UnionWith(Enumerable.Range(first, last - first + 1));
        }

        return lines;
    }

    private static bool IsDocumentationLine(string trimmed) =>
        trimmed.StartsWith("///", StringComparison.Ordinal) && !trimmed.StartsWith("////", StringComparison.Ordinal);

    private static string Rebuild(SourceText text, HashSet<int> removed)
    {
        var builder = new StringBuilder(text.Length);
        bool previousKeptBlank = true;
        bool afterRemoval = false;

        for (int i = 0; i < text.Lines.Count; i++)
        {
            TextLine line = text.Lines[i];
            if (removed.Contains(i))
            {
                afterRemoval = true;
                continue;
            }

            bool blank = string.IsNullOrWhiteSpace(line.ToString());
            if (afterRemoval && blank && previousKeptBlank)
            {
                continue;
            }

            afterRemoval &= blank;
            previousKeptBlank = blank;
            builder.Append(text.ToString(line.SpanIncludingLineBreak));
        }

        return builder.ToString();
    }
}
