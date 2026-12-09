using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace CodeSmellAuditor.Rules;

/// <summary>
/// Checks decided from type and member declarations: static mutable fields, private field naming,
/// constructor size and enum-only files.
/// </summary>
internal static class DeclarationChecks
{
    private const int MaxConstructorParameters = 5;

    public static IEnumerable<PreCheckHit> Run(SourceView view)
    {
        var hits = new List<PreCheckHit>();
        foreach (SyntaxTree tree in view.Trees)
        {
            foreach (SyntaxNode node in tree.GetRoot().DescendantNodes())
            {
                switch (node)
                {
                    case FieldDeclarationSyntax { Parent: TypeDeclarationSyntax owner } field
                        when !owner.IsKind(SyntaxKind.InterfaceDeclaration):
                        hits.AddRange(CheckField(view, owner, field));
                        break;
                    case ConstructorDeclarationSyntax { Parent: TypeDeclarationSyntax owner } constructor:
                        hits.AddRange(CheckConstructor(view, owner, constructor.Identifier, constructor.ParameterList));
                        break;
                    case TypeDeclarationSyntax { ParameterList: { } parameters } type
                        when type.IsKind(SyntaxKind.ClassDeclaration) || type.IsKind(SyntaxKind.StructDeclaration):
                        hits.AddRange(CheckConstructor(view, type, type.Identifier, parameters));
                        break;
                }
            }
        }

        foreach (PreCheckHit hit in hits.DistinctBy(hit => (hit.Line, hit.Check, hit.Message)))
        {
            yield return hit;
        }

        foreach (PreCheckHit hit in StructureChecks.CheckEnumOnlyFile(view))
        {
            yield return hit;
        }
    }

    private static IEnumerable<PreCheckHit> CheckField(SourceView view, TypeDeclarationSyntax owner, FieldDeclarationSyntax field)
    {
        SyntaxTokenList modifiers = field.Modifiers;
        bool isStatic = modifiers.Any(SyntaxKind.StaticKeyword);
        bool isConst = modifiers.Any(SyntaxKind.ConstKeyword);
        bool isReadOnly = modifiers.Any(SyntaxKind.ReadOnlyKeyword);
        bool isPrivate = !modifiers.Any(SyntaxKind.PublicKeyword)
                         && !modifiers.Any(SyntaxKind.ProtectedKeyword)
                         && !modifiers.Any(SyntaxKind.InternalKeyword);
        bool ownerIsStatic = owner.Modifiers.Any(SyntaxKind.StaticKeyword);

        foreach (VariableDeclaratorSyntax variable in field.Declaration.Variables)
        {
            string name = variable.Identifier.ValueText;
            int line = view.LineOf(variable.Identifier);

            if (isStatic && !isReadOnly && !isConst && !ownerIsStatic)
            {
                yield return new PreCheckHit(
                    line,
                    PreCheckNames.StaticMutableField,
                    $"Static mutable field '{name}' in non-static type '{owner.Identifier.ValueText}'; this is shared global state.",
                    view.Evidence(line));
            }

            if (isPrivate && !isStatic && !isConst && FieldNameConvention.IsDisallowed(name))
            {
                yield return new PreCheckHit(
                    line,
                    PreCheckNames.PrivateFieldNaming,
                    $"Private field '{name}' is not camelCase.",
                    view.Evidence(line));
            }
        }
    }

    private static IEnumerable<PreCheckHit> CheckConstructor(
        SourceView view,
        TypeDeclarationSyntax owner,
        SyntaxToken nameToken,
        ParameterListSyntax parameters)
    {
        int count = parameters.Parameters.Count;
        if (count <= MaxConstructorParameters)
        {
            yield break;
        }

        int line = view.LineOf(nameToken);
        yield return new PreCheckHit(
            line,
            PreCheckNames.ConstructorTooLarge,
            $"Constructor of '{owner.Identifier.ValueText}' takes {count} parameters; more than {MaxConstructorParameters} suggests too many dependencies.",
            view.Evidence(line));
    }
}
