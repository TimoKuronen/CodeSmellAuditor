using CodeSmellAuditor.Core;
using CodeSmellAuditor.Infrastructure;
using Xunit;

namespace CodeSmellAuditor.Core.Tests;

public class MarkdownRuleRepositoryTests
{
    [Fact]
    public async Task GetActiveRulesAsync_LoadsMdcFilesOnly()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), $"codesmell-rules-{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempDir);

        try
        {
            await File.WriteAllTextAsync(
                Path.Combine(tempDir, "rule-one.mdc"),
                "---\ndescription: test\n---\nAlways use constructor injection.");

            await File.WriteAllTextAsync(
                Path.Combine(tempDir, "reference-manual.md"),
                "This long reference manual should not be loaded at runtime.");

            await File.WriteAllTextAsync(
                Path.Combine(tempDir, "empty.mdc"),
                "   ");

            var repository = new MarkdownRuleRepository();
            var rules = (await repository.GetActiveRulesAsync(tempDir)).ToList();

            Assert.Single(rules);
            Assert.Equal("rule-one.mdc", rules[0].Name);
            Assert.Contains("constructor injection", rules[0].PromptGuideline);
            Assert.DoesNotContain("description:", rules[0].PromptGuideline);
        }
        finally
        {
            Directory.Delete(tempDir, recursive: true);
        }
    }

    [Fact]
    public async Task GetActiveRulesAsync_ReturnsRulesInOrdinalIgnoreCaseOrder()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), $"codesmell-rules-order-{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempDir);

        try
        {
            await File.WriteAllTextAsync(Path.Combine(tempDir, "20-second.mdc"), "Second rule.");
            await File.WriteAllTextAsync(Path.Combine(tempDir, "00-first.mdc"), "First rule.");
            await File.WriteAllTextAsync(Path.Combine(tempDir, "10-middle.mdc"), "Middle rule.");

            var repository = new MarkdownRuleRepository();
            var rules = (await repository.GetActiveRulesAsync(tempDir)).ToList();

            Assert.Equal(new[] { "00-first.mdc", "10-middle.mdc", "20-second.mdc" }, rules.Select(r => r.Name));
        }
        finally
        {
            Directory.Delete(tempDir, recursive: true);
        }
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
