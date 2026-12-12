namespace CodeSmellAuditor.Core;

/// <summary>
/// Assembles the rule set of an audit: base packs, architecture packs for system audits, and an
/// opt-in stack pack.
/// </summary>
public sealed class RuleSetLoader
{
    private readonly IRuleRepository _ruleRepository;

    public RuleSetLoader(IRuleRepository ruleRepository)
    {
        _ruleRepository = ruleRepository;
    }

    public async Task<IReadOnlyList<AuditRule>> LoadAsync(string rulesPath)
    {
        return (await _ruleRepository.GetActiveRulesAsync(rulesPath)).ToList();
    }

    /// <summary>
    /// Loads base rules from <paramref name="rulesPath"/>, then optionally concatenates
    /// an opt-in stack pack under Rules/Stacks/{stackName}.
    /// When <paramref name="stackRootRulesPath"/> is set (system audits), the stack folder
    /// is resolved from that root instead of from the architecture rules folder.
    /// </summary>
    public async Task<IReadOnlyList<AuditRule>> LoadAsync(
        string rulesPath,
        string? stackName,
        string? stackRootRulesPath = null)
    {
        var combined = new List<AuditRule>(await LoadAsync(rulesPath));

        if (string.IsNullOrWhiteSpace(stackName))
        {
            return combined;
        }

        string stackRulesPath = StorageLayout.StackRulesPath(stackRootRulesPath ?? rulesPath, stackName);
        if (!_ruleRepository.FolderExists(stackRulesPath))
        {
            throw new DirectoryNotFoundException(
                $"Stack rules folder not found: {stackRulesPath}");
        }

        IReadOnlyList<AuditRule> stackRules = await LoadAsync(stackRulesPath);
        if (stackRules.Count == 0)
        {
            throw new InvalidOperationException(
                $"No rule packs found under stack folder: {stackRulesPath}");
        }

        combined.AddRange(stackRules);
        return combined;
    }

    /// <summary>
    /// Loads Architecture rule packs (and optional stack packs from the root Rules folder)
    /// for sniff-system audits.
    /// </summary>
    public async Task<IReadOnlyList<AuditRule>> LoadSystemAsync(
        string rulesPath,
        string? stackName = null)
    {
        string architectureRulesPath = StorageLayout.ArchitectureRulesPath(rulesPath);
        if (!_ruleRepository.FolderExists(architectureRulesPath))
        {
            throw new DirectoryNotFoundException(
                $"Architecture rules folder not found: {architectureRulesPath}");
        }

        IReadOnlyList<AuditRule> architectureRules = await LoadAsync(architectureRulesPath);
        if (architectureRules.Count == 0)
        {
            throw new InvalidOperationException(
                $"No architecture rule packs found under {architectureRulesPath}");
        }

        if (string.IsNullOrWhiteSpace(stackName))
        {
            return architectureRules;
        }

        return await LoadAsync(
            architectureRulesPath,
            stackName,
            stackRootRulesPath: rulesPath);
    }
}
