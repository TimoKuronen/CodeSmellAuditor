using CodeSmellAuditor.Core;

namespace CodeSmellAuditor.Infrastructure;

/// <summary>
/// Source files on the local disk.
/// </summary>
public sealed class FileSystemSourceFiles : ISourceFileStore
{
    public IReadOnlyList<string> EnumerateTargetFiles(string targetsPath)
    {
        return Directory.GetFiles(targetsPath, "*.cs")
            .OrderBy(path => path, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    public IReadOnlyList<string> ResolveExistingCsPaths(
        IReadOnlyList<string> filePaths,
        int minimumCount,
        string commandName)
    {
        if (filePaths.Count < minimumCount)
        {
            throw new ArgumentException(
                minimumCount <= 1
                    ? $"{commandName} requires at least one path to a .cs file."
                    : $"{commandName} requires at least two paths to .cs files.",
                nameof(filePaths));
        }

        var absolutePaths = new List<string>(filePaths.Count);
        foreach (string filePath in filePaths)
        {
            string absolutePath = Path.GetFullPath(filePath);
            if (!File.Exists(absolutePath))
            {
                throw new FileNotFoundException(
                    $"{commandName} target not found: {absolutePath}",
                    absolutePath);
            }

            if (!absolutePath.EndsWith(".cs", StringComparison.OrdinalIgnoreCase))
            {
                throw new ArgumentException(
                    $"{commandName} path must be a .cs file: {absolutePath}");
            }

            absolutePaths.Add(absolutePath);
        }

        return absolutePaths;
    }

    public async Task<SourceFile> ReadAsync(string filePath, CancellationToken cancellationToken = default)
    {
        string absolutePath = Path.GetFullPath(filePath);
        if (!File.Exists(absolutePath))
        {
            throw new FileNotFoundException($"Audit target not found: {absolutePath}", absolutePath);
        }

        if (!absolutePath.EndsWith(".cs", StringComparison.OrdinalIgnoreCase))
        {
            throw new ArgumentException($"Audit path must be a .cs file: {absolutePath}");
        }

        return new SourceFile(absolutePath, await File.ReadAllTextAsync(absolutePath, cancellationToken));
    }
}
