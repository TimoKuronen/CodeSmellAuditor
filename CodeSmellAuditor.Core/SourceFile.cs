namespace CodeSmellAuditor.Core;

/// <summary>
/// A C# file under audit with its full text.
/// </summary>
public sealed record SourceFile(string FilePath, string Content);
