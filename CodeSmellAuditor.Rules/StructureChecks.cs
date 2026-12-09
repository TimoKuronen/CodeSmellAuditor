using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace CodeSmellAuditor.Rules;

/// <summary>
/// File-level structure checks: one primary type per file, file name matching that type, and files
/// that hold only a non-public enum. Delegates are not counted as types.
/// </summary>
internal static class StructureChecks
{
    public static IEnumerable<PreCheckHit> CheckTopLevelTypes(string filePath, SourceView view)
    {
        IReadOnlyList<TopLevelType> types = FindTopLevelTypes(view);

        if (types.Count > 1)
        {
            string names = string.Join(", ", types.Select(type => type.Name));
            yield return new PreCheckHit(
                types[1].Line,
                PreCheckNames.MultipleTopLevelTypes,
                $"{types.Count} top-level types in one file ({names}); keep one primary type per file.",
                view.Evidence(types[1].Line));
        }

        if (types.Count == 1)
        {
            string baseName = Path.GetFileNameWithoutExtension(filePath);
            string typeName = types[0].Name;
            bool matches = string.Equals(baseName, typeName, StringComparison.Ordinal)
                           || baseName.StartsWith(typeName + ".", StringComparison.Ordinal);

            if (!matches)
            {
                yield return new PreCheckHit(
                    types[0].Line,
                    PreCheckNames.FileNameMismatch,
                    $"File name '{baseName}' does not match its only type '{typeName}'.",
                    view.Evidence(types[0].Line));
            }
        }
    }

    public static IEnumerable<PreCheckHit> CheckEnumOnlyFile(SourceView view)
    {
        IReadOnlyList<TopLevelType> types = FindTopLevelTypes(view);
        if (types.Count != 1 || !types[0].IsEnum || types[0].IsPublic)
        {
            yield break;
        }

        TopLevelType enumType = types[0];
        yield return new PreCheckHit(
            enumType.NameLine,
            PreCheckNames.EnumOnlyFile,
            $"File holds only the non-public enum '{enumType.Name}'; nest it in its owner unless several types share it.",
            view.Evidence(enumType.NameLine));
    }

    public static IReadOnlyList<TopLevelType> FindTopLevelTypes(SourceView view)
    {
        var found = new List<TopLevelType>();
        foreach (SyntaxTree tree in view.Trees)
        {
            Collect(((CompilationUnitSyntax)tree.GetRoot()).Members, view, found);
        }

        return found
            .DistinctBy(type => (type.Name, type.Line))
            .OrderBy(type => type.Line)
            .ToList();
    }

    private static void Collect(SyntaxList<MemberDeclarationSyntax> members, SourceView view, List<TopLevelType> found)
    {
        foreach (MemberDeclarationSyntax member in members)
        {
            switch (member)
            {
                case BaseNamespaceDeclarationSyntax declaration:
                    Collect(declaration.Members, view, found);
                    break;
                case BaseTypeDeclarationSyntax type:
                    found.Add(new TopLevelType(
                        type.Identifier.ValueText,
                        view.LineOf(type.GetFirstToken()),
                        view.LineOf(type.Identifier),
                        type is EnumDeclarationSyntax,
                        type.Modifiers.Any(SyntaxKind.PublicKeyword)));
                    break;
            }
        }
    }
}
