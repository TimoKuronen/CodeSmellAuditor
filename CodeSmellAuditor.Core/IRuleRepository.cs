namespace CodeSmellAuditor.Core;

/// <summary>
/// Source of the rule packs an audit is judged against.
/// </summary>
public interface IRuleRepository
{
    bool FolderExists(string rulesFolderPath);

    Task<IEnumerable<AuditRule>> GetActiveRulesAsync(string rulesFolderPath);
}
