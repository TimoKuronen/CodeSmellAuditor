using CodeSmellAuditor.Core;
using CodeSmellAuditor.Infrastructure;
using Xunit;

namespace CodeSmellAuditor.Tests;

public class RuleSetLoaderTests
{
    [Fact]
    public async Task LoadRulesAsync_WithStack_ConcatenatesBaseAndStackRules()
    {
        using var workspace = new TempDirectory();

        string rulesPath = workspace.File("Rules");
        string stackPath = Path.Combine(rulesPath, "Stacks", "Unity");
        Directory.CreateDirectory(rulesPath);
        Directory.CreateDirectory(stackPath);

        await File.WriteAllTextAsync(Path.Combine(rulesPath, "base.mdc"), "Base rule body.");
        await File.WriteAllTextAsync(Path.Combine(stackPath, "unity.mdc"), "Unity rule body.");

        var loader = new RuleSetLoader(new MarkdownRuleRepository());

        IReadOnlyList<AuditRule> baseOnly = await loader.LoadAsync(rulesPath);
        IReadOnlyList<AuditRule> withStack = await loader.LoadAsync(rulesPath, "Unity");

        Assert.Single(baseOnly);
        Assert.Equal(2, withStack.Count);
        Assert.Contains(withStack, r => r.Name == "base.mdc");
        Assert.Contains(withStack, r => r.Name == "unity.mdc");
    }

    [Fact]
    public async Task LoadRulesAsync_WithStack_UsesStackRootWhenProvided()
    {
        using var workspace = new TempDirectory();

        string rulesPath = workspace.File("Rules");
        string architecturePath = Path.Combine(rulesPath, "Architecture");
        string stackPath = Path.Combine(rulesPath, "Stacks", "Unity");
        Directory.CreateDirectory(architecturePath);
        Directory.CreateDirectory(stackPath);

        await File.WriteAllTextAsync(Path.Combine(architecturePath, "arch.mdc"), "Architecture rule.");
        await File.WriteAllTextAsync(Path.Combine(stackPath, "unity.mdc"), "Unity rule.");

        var loader = new RuleSetLoader(new MarkdownRuleRepository());

        IReadOnlyList<AuditRule> rules = await loader.LoadAsync(
            architecturePath,
            "Unity",
            stackRootRulesPath: rulesPath);

        Assert.Equal(2, rules.Count);
        Assert.Contains(rules, r => r.Name == "arch.mdc");
        Assert.Contains(rules, r => r.Name == "unity.mdc");
    }

    [Fact]
    public async Task LoadRulesAsync_WithMissingStack_Throws()
    {
        using var workspace = new TempDirectory();

        string rulesPath = workspace.File("Rules");
        Directory.CreateDirectory(rulesPath);

        var loader = new RuleSetLoader(new MarkdownRuleRepository());

        await Assert.ThrowsAsync<DirectoryNotFoundException>(() =>
            loader.LoadAsync(rulesPath, "Unity"));
    }

    [Fact]
    public async Task LoadSystemRulesAsync_LoadsArchitectureAndOptionalStack()
    {
        using var workspace = new TempDirectory();

        string rulesPath = workspace.File("Rules");
        string architecturePath = Path.Combine(rulesPath, "Architecture");
        string stackPath = Path.Combine(rulesPath, "Stacks", "Unity");
        Directory.CreateDirectory(architecturePath);
        Directory.CreateDirectory(stackPath);

        await File.WriteAllTextAsync(Path.Combine(architecturePath, "arch.mdc"), "Architecture rule.");
        await File.WriteAllTextAsync(Path.Combine(stackPath, "unity.mdc"), "Unity rule.");

        var loader = new RuleSetLoader(new MarkdownRuleRepository());

        IReadOnlyList<AuditRule> architectureOnly = await loader.LoadSystemAsync(rulesPath);
        IReadOnlyList<AuditRule> withStack = await loader.LoadSystemAsync(rulesPath, "Unity");

        Assert.Single(architectureOnly);
        Assert.Equal(2, withStack.Count);
        Assert.Contains(withStack, r => r.Name == "arch.mdc");
        Assert.Contains(withStack, r => r.Name == "unity.mdc");
    }

    [Fact]
    public async Task LoadSystemRulesAsync_ThrowsWhenArchitectureFolderMissing()
    {
        using var workspace = new TempDirectory();

        string rulesPath = workspace.File("Rules");
        Directory.CreateDirectory(rulesPath);

        var loader = new RuleSetLoader(new MarkdownRuleRepository());

        await Assert.ThrowsAsync<DirectoryNotFoundException>(() =>
            loader.LoadSystemAsync(rulesPath));
    }
}
