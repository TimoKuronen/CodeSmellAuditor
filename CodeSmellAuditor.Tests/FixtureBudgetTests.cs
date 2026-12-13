using CodeSmellAuditor.Core;
using CodeSmellAuditor.Eval;
using CodeSmellAuditor.Infrastructure;
using Xunit;

namespace CodeSmellAuditor.Tests;

public class FixtureBudgetTests
{
    private static readonly string FixturesDir = Path.Combine(AppContext.BaseDirectory, "Fixtures");
    private static readonly string RulesDir = Path.Combine(AppContext.BaseDirectory, "Rules");

    public static TheoryData<string> AnswerKeys =>
        new(Directory.GetFiles(FixturesDir, "*.key.json").Select(path => Path.GetFileName(path)));

    [Theory]
    [MemberData(nameof(AnswerKeys))]
    public async Task FixturePrompt_FitsInputBudget(string keyFile)
    {
        AnswerKey key = AnswerKey.Load(Path.Combine(FixturesDir, keyFile));
        IReadOnlyList<AuditRule> rules =
            await new RuleSetLoader(new MarkdownRuleRepository()).LoadAsync(RulesDir, key.Stack);
        var file = new SourceFile(key.Fixture, File.ReadAllText(Path.Combine(FixturesDir, key.Fixture)));

        AuditPromptBuilder.ValidateBudget(
            WithCrlf(AuditPromptBuilder.BuildSystemPrompt(rules)),
            WithCrlf(AuditPromptBuilder.BuildUserPrompt(file)),
            new AuditConfiguration());
    }

    // CRLF is the longest form a checkout produces, so the result does not depend on the platform.
    private static string WithCrlf(string text) => text.ReplaceLineEndings("\r\n");
}
