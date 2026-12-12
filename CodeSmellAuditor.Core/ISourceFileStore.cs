namespace CodeSmellAuditor.Core;

/// <summary>
/// Access to the C# files under audit.
/// </summary>
public interface ISourceFileStore
{
    /// <summary>
    /// The <c>.cs</c> files directly in a folder, in name order.
    /// </summary>
    IReadOnlyList<string> EnumerateTargetFiles(string targetsPath);

    /// <summary>
    /// Resolves caller paths to existing absolute <c>.cs</c> files. Enforces a minimum count.
    /// </summary>
    IReadOnlyList<string> ResolveExistingCsPaths(
        IReadOnlyList<string> filePaths,
        int minimumCount,
        string commandName);

    /// <summary>
    /// Reads one existing <c>.cs</c> file; the returned path is absolute.
    /// </summary>
    Task<SourceFile> ReadAsync(string filePath, CancellationToken cancellationToken = default);
}
