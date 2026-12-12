using System.Text.RegularExpressions;
using CodeSmellAuditor.Core;

namespace CodeSmellAuditor.Infrastructure;

/// <summary>
/// Loads <c>.mdc</c> rule packs from one folder in file name order, without their front matter.
/// </summary>
public sealed partial class MarkdownRuleRepository : IRuleRepository
{
    public bool FolderExists(string rulesFolderPath) => Directory.Exists(rulesFolderPath);

    public async Task<IEnumerable<AuditRule>> GetActiveRulesAsync(string rulesFolderPath)
    {
        if (!Directory.Exists(rulesFolderPath))
        {
            throw new DirectoryNotFoundException($"Rules directory not found: {rulesFolderPath}");
        }

        var loadedRules = new List<AuditRule>();

        IEnumerable<string> ruleFiles = Directory.EnumerateFiles(rulesFolderPath, "*.*")
            .Where(file => file.EndsWith(".mdc", StringComparison.OrdinalIgnoreCase))
            .OrderBy(file => file, StringComparer.OrdinalIgnoreCase);

        foreach (string filePath in ruleFiles)
        {
            string content = await File.ReadAllTextAsync(filePath);
            if (string.IsNullOrWhiteSpace(content))
            {
                continue;
            }

            string ruleName = Path.GetFileName(filePath);
            string guidelineBody = StripFrontMatter(content.Trim());

            loadedRules.Add(new AuditRule(ruleName, guidelineBody));
        }

        return loadedRules;
    }

    /// <summary>
    /// Removes a leading block fenced by lines that hold only <c>---</c>. Content without a complete
    /// block is returned as it is.
    /// </summary>
    public static string StripFrontMatter(string content)
    {
        Match frontMatter = FrontMatterPattern().Match(content);
        return frontMatter.Success ? content[frontMatter.Length..].Trim() : content;
    }

    [GeneratedRegex(@"\A---[ \t]*\r?\n(?:.*\n)*?---[ \t]*(?:\r?\n|\z)")]
    private static partial Regex FrontMatterPattern();
}
