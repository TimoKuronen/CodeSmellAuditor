namespace CodeSmellAuditor.Core;

/// <summary>
/// Where rule packs and reports sit relative to the base rules folder. Paths only; nothing is
/// read or created.
/// </summary>
public static class StorageLayout
{
    public static string ArchitectureRulesPath(string rulesPath) => Path.Combine(rulesPath, "Architecture");

    public static string StackRulesPath(string rulesPath, string stackName)
    {
        if (string.IsNullOrWhiteSpace(stackName))
        {
            throw new ArgumentException("Stack name must not be empty.", nameof(stackName));
        }

        string trimmed = stackName.Trim();
        if (trimmed.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0
            || trimmed.Contains('/')
            || trimmed.Contains('\\')
            || trimmed.Contains("..", StringComparison.Ordinal))
        {
            throw new ArgumentException(
                $"Invalid stack name '{stackName}'. Use a single folder name such as Unity.",
                nameof(stackName));
        }

        return Path.Combine(rulesPath, "Stacks", trimmed);
    }

    /// <summary>
    /// The reports folder beside the rules folder.
    /// </summary>
    public static string ReportsDirectory(string rulesPath)
    {
        string basePath = Path.GetDirectoryName(rulesPath.TrimEnd(Path.DirectorySeparatorChar))
                          ?? throw new InvalidOperationException("Invalid base storage path.");
        return Path.Combine(basePath, "Reports");
    }
}
