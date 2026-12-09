using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

namespace CodeSmellAuditor.Rules;

/// <summary>
/// A parsed source file. Code in an inactive conditional block is only text to the parser, so a
/// second tree is parsed with every symbol named by a conditional directive defined; each block is
/// then live in at least one tree, and a line that is live in neither contributes no comment text.
/// </summary>
internal sealed class SourceView
{
    private SourceView(SourceText text, IReadOnlyList<SyntaxTree> trees, IReadOnlyList<LineInfo> lines)
    {
        Text = text;
        Trees = trees;
        Lines = lines;
    }

    public SourceText Text { get; }

    public IReadOnlyList<SyntaxTree> Trees { get; }

    /// <summary>
    /// One entry per source line, merged across the trees.
    /// </summary>
    public IReadOnlyList<LineInfo> Lines { get; }

    public static SourceView Parse(string content)
    {
        SourceText text = SourceText.From(content);
        SyntaxTree primary = CSharpSyntaxTree.ParseText(text, new CSharpParseOptions(LanguageVersion.Latest));
        var trees = new List<SyntaxTree> { primary };

        string[] symbols = ConditionSymbols(primary);
        if (symbols.Length > 0)
        {
            trees.Add(CSharpSyntaxTree.ParseText(
                text,
                new CSharpParseOptions(LanguageVersion.Latest, preprocessorSymbols: symbols)));
        }

        List<List<(LineInfo Info, bool Disabled)>> perTree = trees.Select(tree => BuildLines(tree, text)).ToList();
        var merged = new List<LineInfo>(text.Lines.Count);
        for (int i = 0; i < text.Lines.Count; i++)
        {
            LineInfo? live = null;
            foreach (List<(LineInfo Info, bool Disabled)> lines in perTree)
            {
                if (!lines[i].Disabled)
                {
                    live = lines[i].Info;
                    break;
                }
            }

            merged.Add(live ?? new LineInfo(i + 1, text.Lines[i].ToString(), string.Empty, false, true));
        }

        return new SourceView(text, trees, merged);
    }

    /// <summary>
    /// The 1-based line a position falls on.
    /// </summary>
    public int LineOf(int position) => Text.Lines.GetLineFromPosition(position).LineNumber + 1;

    public int LineOf(SyntaxToken token) => LineOf(token.SpanStart);

    /// <summary>
    /// The trimmed text of a 1-based line, used as the evidence of a finding.
    /// </summary>
    public string Evidence(int line) => Lines[line - 1].Raw.Trim();

    private static string[] ConditionSymbols(SyntaxTree tree) =>
        tree.GetRoot()
            .DescendantTrivia(descendIntoTrivia: true)
            .Where(trivia => trivia.IsKind(SyntaxKind.IfDirectiveTrivia) || trivia.IsKind(SyntaxKind.ElifDirectiveTrivia))
            .SelectMany(trivia => ((ConditionalDirectiveTriviaSyntax)trivia.GetStructure()!)
                .Condition
                .DescendantNodesAndSelf()
                .OfType<IdentifierNameSyntax>()
                .Select(name => name.Identifier.ValueText))
            .Distinct(StringComparer.Ordinal)
            .ToArray();

    private static List<(LineInfo Info, bool Disabled)> BuildLines(SyntaxTree tree, SourceText text)
    {
        int count = text.Lines.Count;
        StringBuilder[] comments = new StringBuilder[count];
        bool[] isDoc = new bool[count];
        bool[] hasCode = new bool[count];
        bool[] disabled = new bool[count];
        SyntaxNode root = tree.GetRoot();

        foreach (SyntaxToken token in root.DescendantTokens())
        {
            if (token.Span.Length > 0)
            {
                MarkLines(text, token.Span, hasCode);
            }
        }

        foreach (SyntaxTrivia trivia in root.DescendantTrivia(descendIntoTrivia: true))
        {
            switch (trivia.Kind())
            {
                case SyntaxKind.DisabledTextTrivia:
                    MarkLines(text, trivia.Span, disabled);
                    break;
                case SyntaxKind.SingleLineCommentTrivia:
                    AddComment(text, trivia.Span, "//", comments, isDoc, markDoc: false);
                    break;
                case SyntaxKind.SingleLineDocumentationCommentTrivia:
                    AddComment(text, trivia.Span, "///", comments, isDoc, markDoc: true);
                    break;
                case SyntaxKind.MultiLineCommentTrivia:
                case SyntaxKind.MultiLineDocumentationCommentTrivia:
                    AddBlockComment(text, trivia.Span, comments);
                    break;
                default:
                    if (trivia.IsDirective)
                    {
                        MarkLines(text, trivia.Span, hasCode);
                    }

                    break;
            }
        }

        var lines = new List<(LineInfo, bool)>(count);
        for (int i = 0; i < count; i++)
        {
            lines.Add((
                new LineInfo(i + 1, text.Lines[i].ToString(), comments[i]?.ToString() ?? string.Empty, isDoc[i], hasCode[i]),
                disabled[i]));
        }

        return lines;
    }

    private static void MarkLines(SourceText text, TextSpan span, bool[] marks)
    {
        int first = text.Lines.GetLineFromPosition(span.Start).LineNumber;
        int last = text.Lines.GetLineFromPosition(Math.Max(span.Start, span.End - 1)).LineNumber;
        for (int line = first; line <= last; line++)
        {
            marks[line] = true;
        }
    }

    private static void AddComment(
        SourceText text,
        TextSpan span,
        string delimiter,
        StringBuilder[] comments,
        bool[] isDoc,
        bool markDoc)
    {
        int first = text.Lines.GetLineFromPosition(span.Start).LineNumber;
        int last = text.Lines.GetLineFromPosition(Math.Max(span.Start, span.End - 1)).LineNumber;
        for (int line = first; line <= last; line++)
        {
            string segment = Segment(text, line, span).TrimStart();
            if (!segment.StartsWith(delimiter, StringComparison.Ordinal))
            {
                continue;
            }

            (comments[line] ??= new StringBuilder()).Append(segment, delimiter.Length, segment.Length - delimiter.Length);
            isDoc[line] |= markDoc;
        }
    }

    private static void AddBlockComment(SourceText text, TextSpan span, StringBuilder[] comments)
    {
        int first = text.Lines.GetLineFromPosition(span.Start).LineNumber;
        int last = text.Lines.GetLineFromPosition(Math.Max(span.Start, span.End - 1)).LineNumber;
        for (int line = first; line <= last; line++)
        {
            string segment = Segment(text, line, span);
            if (line == first && segment.StartsWith("/*", StringComparison.Ordinal))
            {
                segment = segment[2..];
            }

            if (line == last && segment.EndsWith("*/", StringComparison.Ordinal))
            {
                segment = segment[..^2];
            }

            (comments[line] ??= new StringBuilder()).Append(segment);
        }
    }

    private static string Segment(SourceText text, int line, TextSpan span)
    {
        TextLine textLine = text.Lines[line];
        int start = Math.Max(textLine.Start, span.Start);
        int end = Math.Min(textLine.End, span.End);
        return end > start ? text.ToString(TextSpan.FromBounds(start, end)) : string.Empty;
    }
}
