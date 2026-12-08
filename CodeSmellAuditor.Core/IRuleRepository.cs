namespace CodeSmellAuditor.Core;

/// <summary>
/// Source of the rule packs an audit is judged against.
/// </summary>
public interface IRuleRepository
{
    Task<IEnumerable<AuditRule>> GetActiveRulesAsync(string rulesFolderPath);
}
