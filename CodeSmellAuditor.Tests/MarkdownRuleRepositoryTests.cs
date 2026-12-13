using CodeSmellAuditor.Core;
using CodeSmellAuditor.Infrastructure;
using Xunit;

namespace CodeSmellAuditor.Tests;

public class MarkdownRuleRepositoryTests
{
    [Fact]
    public async Task GetActiveRulesAsync_LoadsMdcFilesOnly()
    {
        using var folder = new TempDirectory();

        folder.Write("rule-one.mdc", "---\ndescription: test\n---\nAlways use constructor injection.");

        folder.Write("reference-manual.md", "This long reference manual should not be loaded at runtime.");

        folder.Write("empty.mdc", "   ");

        var repository = new MarkdownRuleRepository();
        var rules = (await repository.GetActiveRulesAsync(folder.Root)).ToList();

        Assert.Single(rules);
        Assert.Equal("rule-one.mdc", rules[0].Name);
        Assert.Contains("constructor injection", rules[0].PromptGuideline);
        Assert.DoesNotContain("description:", rules[0].PromptGuideline);
    }

    [Fact]
    public async Task GetActiveRulesAsync_ReturnsRulesInOrdinalIgnoreCaseOrder()
    {
        using var folder = new TempDirectory();

        folder.Write("20-second.mdc", "Second rule.");
        folder.Write("00-first.mdc", "First rule.");
        folder.Write("10-middle.mdc", "Middle rule.");

        var repository = new MarkdownRuleRepository();
        var rules = (await repository.GetActiveRulesAsync(folder.Root)).ToList();

        Assert.Equal(new[] { "00-first.mdc", "10-middle.mdc", "20-second.mdc" }, rules.Select(r => r.Name));
    }

    [Fact]
    public async Task GetActiveRulesAsync_ThrowsWhenFolderMissing()
    {
        var repository = new MarkdownRuleRepository();
        string missingPath = Path.Combine(Path.GetTempPath(), $"missing-{Guid.NewGuid():N}");

        await Assert.ThrowsAsync<DirectoryNotFoundException>(
            () => repository.GetActiveRulesAsync(missingPath));
    }

    [Theory]
    [InlineData("---\nkey: value\n---\nBody text", "Body text")]
    [InlineData("---\r\nkey: value\r\n---\r\nBody text", "Body text")]
    [InlineData("---\ndescription: a --- b\n---\nBody text", "Body text")]
    [InlineData("---\nkey: value\n---\nBody\n\n---\n\nMore", "Body\n\n---\n\nMore")]
    [InlineData("---\nkey: value without end", "---\nkey: value without end")]
    [InlineData("--- not a fence\nBody\n---\nMore", "--- not a fence\nBody\n---\nMore")]
    [InlineData("No front matter here", "No front matter here")]
    public void StripFrontMatter_RemovesYamlHeader(string input, string expected)
    {
        Assert.Equal(expected, MarkdownRuleRepository.StripFrontMatter(input));
    }
}
