using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace CodeSmellAuditor.Rules;

/// <summary>
/// Checks decided from code and comment patterns: empty catch blocks, hidden dependency lookups,
/// non-ASCII comment text, and regions. Stack-specific patterns apply only to their stack.
/// </summary>
internal static class PatternChecks
{
    private const string UnityStack = "Unity";

    private static readonly HashSet<string> UnityFindNames = new(StringComparer.Ordinal)
    {
        "FindObjectOfType", "FindObjectsOfType", "FindFirstObjectByType", "FindAnyObjectByType",
        "FindObjectsByType", "FindGameObjectWithTag", "FindGameObjectsWithTag"
    };

    private sealed record Lookup(int Position, bool IsLocator, string Text);

    public static IEnumerable<PreCheckHit> Run(SourceView view, string? stackName)
    {
        bool unity = string.Equals(stackName, UnityStack, StringComparison.OrdinalIgnoreCase);

        foreach (PreCheckHit hit in CheckEmptyCatch(view))
        {
            yield return hit;
        }

        foreach (PreCheckHit hit in CheckHiddenDependencyLookups(view, unity))
        {
            yield return hit;
        }

        foreach (PreCheckHit hit in CheckNonAsciiComments(view))
        {
            yield return hit;
        }

        if (unity)
        {
            foreach (PreCheckHit hit in CheckRegions(view))
            {
                yield return hit;
            }
        }
    }

    private static IEnumerable<PreCheckHit> CheckEmptyCatch(SourceView view)
    {
        IEnumerable<int> lines = view.Trees
            .SelectMany(tree => tree.GetRoot().DescendantNodes().OfType<CatchClauseSyntax>())
            .Where(clause => clause.Block.Statements.Count == 0)
            .Select(clause => view.LineOf(clause.CatchKeyword))
            .Distinct()
            .Order();

        foreach (int line in lines)
        {
            yield return new PreCheckHit(
                line,
                PreCheckNames.EmptyCatch,
                "Empty catch block swallows the exception; handle it, log it, or let it propagate.",
                view.Evidence(line));
        }
    }

    private static IEnumerable<PreCheckHit> CheckHiddenDependencyLookups(SourceView view, bool unity)
    {
        var perLine = new SortedDictionary<int, Lookup>();

        foreach (SyntaxTree tree in view.Trees)
        {
            foreach (SyntaxNode node in tree.GetRoot().DescendantNodes())
            {
                foreach (Lookup lookup in LookupsOf(node, unity))
                {
                    int line = view.LineOf(lookup.Position);
                    if (!perLine.TryGetValue(line, out Lookup? current) || Outranks(lookup, current))
                    {
                        perLine[line] = lookup;
                    }
                }
            }
        }

        foreach ((int line, Lookup lookup) in perLine)
        {
            yield return new PreCheckHit(
                line,
                PreCheckNames.HiddenDependencyLookup,
                $"Hidden dependency lookup ({lookup.Text}); inject the dependency instead of resolving it at the call site.",
                view.Evidence(line));
        }
    }

    private static bool Outranks(Lookup candidate, Lookup current) =>
        candidate.IsLocator != current.IsLocator
            ? candidate.IsLocator
            : candidate.Position < current.Position;

    private static IEnumerable<Lookup> LookupsOf(SyntaxNode node, bool unity)
    {
        if (node is MemberAccessExpressionSyntax { Expression: var expression } access
            && access.IsKind(SyntaxKind.SimpleMemberAccessExpression)
            && LastIdentifier(expression) is { } owner)
        {
            if (owner.ValueText == "ServiceLocator")
            {
                yield return new Lookup(owner.SpanStart, true, "ServiceLocator.");
            }

            if (unity && owner.ValueText == "GameObject" && access.Name.Identifier.ValueText == "Find" && IsInvoked(access))
            {
                yield return new Lookup(owner.SpanStart, false, "GameObject.Find(");
            }

            string member = access.Name.Identifier.ValueText;
            if (unity && owner.ValueText == "Resources" && member.StartsWith("Load", StringComparison.Ordinal))
            {
                if (access.Name is GenericNameSyntax)
                {
                    yield return new Lookup(owner.SpanStart, false, $"Resources.{member}<");
                }
                else if (IsInvoked(access))
                {
                    yield return new Lookup(owner.SpanStart, false, $"Resources.{member}(");
                }
            }
        }

        if (unity && node is SimpleNameSyntax name && UnityFindNames.Contains(name.Identifier.ValueText))
        {
            yield return new Lookup(name.SpanStart, false, name.Identifier.ValueText);
        }
    }

    private static bool IsInvoked(MemberAccessExpressionSyntax access) =>
        access.Parent is InvocationExpressionSyntax invocation && invocation.Expression == access;

    private static SyntaxToken? LastIdentifier(ExpressionSyntax expression) => expression switch
    {
        IdentifierNameSyntax identifier => identifier.Identifier,
        MemberAccessExpressionSyntax { Name: IdentifierNameSyntax identifier } => identifier.Identifier,
        _ => null
    };

    private static IEnumerable<PreCheckHit> CheckNonAsciiComments(SourceView view)
    {
        List<LineInfo> affected = view.Lines.Where(line => line.Comment.Any(c => c > 127)).ToList();
        if (affected.Count == 0)
        {
            yield break;
        }

        yield return new PreCheckHit(
            affected[0].Number,
            PreCheckNames.NonAsciiComment,
            $"{affected.Count} comment line(s) contain non-ASCII characters; use plain ASCII in comments.",
            affected[0].Raw.Trim());
    }

    private static IEnumerable<PreCheckHit> CheckRegions(SourceView view)
    {
        List<int> regions = view.Trees
            .SelectMany(tree => tree.GetRoot()
                .DescendantTrivia(descendIntoTrivia: true)
                .Where(trivia => trivia.IsKind(SyntaxKind.RegionDirectiveTrivia))
                .Select(trivia => view.LineOf(trivia.SpanStart)))
            .Distinct()
            .Where(line => !RegionConvention.IsStructured(RegionConvention.NameOf(view.Lines[line - 1].Raw)))
            .Order()
            .ToList();

        if (regions.Count == 0)
        {
            yield break;
        }

        yield return new PreCheckHit(
            regions[0],
            PreCheckNames.RegionBlock,
            $"{regions.Count} #region block(s) outside the fixed names (Serialized Fields, Lifecycle, Public API, Private Helpers); the default is no regions.",
            view.Evidence(regions[0]));
    }
}
