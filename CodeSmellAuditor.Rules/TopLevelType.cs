namespace CodeSmellAuditor.Rules;

/// <summary>
/// A type declared directly in a file or in a namespace of it. <c>Line</c> is the first line of the
/// declaration including attributes; <c>NameLine</c> is the line that names the type.
/// </summary>
internal sealed record TopLevelType(string Name, int Line, int NameLine, bool IsEnum, bool IsPublic);
