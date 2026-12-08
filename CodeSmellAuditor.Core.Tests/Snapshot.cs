using Xunit;

namespace CodeSmellAuditor.Core.Tests;

/// <summary>
/// Compares text with an approved file under Snapshots, ignoring line-ending differences. On a
/// mismatch the actual text is written next to the approved copy in the test output folder.
/// </summary>
internal static class Snapshot
{
    private static readonly string Folder = Path.Combine(AppContext.BaseDirectory, "Snapshots");

    public static void Matches(string name, string actual)
    {
        string approvedPath = Path.Combine(Folder, $"{name}.txt");
        string approved = File.Exists(approvedPath) ? Normalize(File.ReadAllText(approvedPath)) : string.Empty;
        string normalized = Normalize(actual);

        if (approved != normalized)
        {
            Directory.CreateDirectory(Folder);
            File.WriteAllText(Path.Combine(Folder, $"{name}.received.txt"), normalized);
        }

        Assert.Equal(approved, normalized);
    }

    private static string Normalize(string text) => text.ReplaceLineEndings("\n").TrimEnd('\n') + "\n";
}
