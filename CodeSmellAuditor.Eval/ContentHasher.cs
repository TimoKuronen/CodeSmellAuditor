using System.Security.Cryptography;
using System.Text;

namespace CodeSmellAuditor.Eval;

/// <summary>
/// Short content hash over a set of files, stable across line-ending and BOM differences.
/// </summary>
public static class ContentHasher
{
    public static string Hash(string baseDirectory, IEnumerable<string> files)
    {
        using var sha = SHA256.Create();
        foreach (string file in files.OrderBy(f => f, StringComparer.Ordinal))
        {
            string relative = Path.GetRelativePath(baseDirectory, file).Replace('\\', '/');
            string content = File.ReadAllText(file).Replace("\r\n", "\n");
            byte[] bytes = Encoding.UTF8.GetBytes(relative + "\n" + content + "\n");
            sha.TransformBlock(bytes, 0, bytes.Length, null, 0);
        }

        sha.TransformFinalBlock(Array.Empty<byte>(), 0, 0);
        return Convert.ToHexString(sha.Hash!)[..8].ToLowerInvariant();
    }

    public static string HashText(params string[] texts)
    {
        using var sha = SHA256.Create();
        foreach (string text in texts)
        {
            byte[] bytes = Encoding.UTF8.GetBytes(text.Replace("\r\n", "\n") + "\n");
            sha.TransformBlock(bytes, 0, bytes.Length, null, 0);
        }

        sha.TransformFinalBlock(Array.Empty<byte>(), 0, 0);
        return Convert.ToHexString(sha.Hash!)[..8].ToLowerInvariant();
    }

    /// <summary>
    /// Hashes every <c>.cs</c> file under the given project folders, recursively, skipping build output.
    /// File names are taken relative to <paramref name="baseDirectory"/>.
    /// </summary>
    public static string HashSourceTrees(string baseDirectory, IEnumerable<string> projectDirectories)
    {
        string[] excluded =
        [
            $"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}",
            $"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}"
        ];

        IEnumerable<string> files = projectDirectories
            .Where(Directory.Exists)
            .SelectMany(directory => Directory.GetFiles(directory, "*.cs", SearchOption.AllDirectories))
            .Where(file => !excluded.Any(segment => file.Contains(segment, StringComparison.OrdinalIgnoreCase)));

        return Hash(baseDirectory, files);
    }

    public static string HashDirectory(string directory, string searchPattern, SearchOption option = SearchOption.TopDirectoryOnly) =>
        Hash(directory, Directory.Exists(directory) ? Directory.GetFiles(directory, searchPattern, option) : Array.Empty<string>());
}
