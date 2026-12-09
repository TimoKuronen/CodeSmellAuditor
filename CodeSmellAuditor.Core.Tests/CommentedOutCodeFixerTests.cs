using CodeSmellAuditor.Core;
using CodeSmellAuditor.Fix;
using CodeSmellAuditor.Rules;
using Xunit;

namespace CodeSmellAuditor.Core.Tests;

public class CommentedOutCodeFixerTests
{
    private static Task<FixerOutput> Fix(string source) =>
        new CommentedOutCodeFixer().FixAsync(new FixInput("Sample.cs", source), CancellationToken.None);

    private static IReadOnlyList<int> PreCheckLines(string source) =>
        SourcePreChecks.Run(new SourceFile("Sample.cs", source))
            .Where(f => f.Check == PreCheckNames.CommentedOutCode)
            .Select(f => f.Line)
            .ToList();

    [Fact]
    public async Task RemovesARun_KeepsTheCode()
    {
        const string source = "class A\n{\n    int a;\n    // int b;\n    // Run();\n    int c;\n}\n";

        FixerOutput output = await Fix(source);

        FixChange change = Assert.Single(output.Changes);
        Assert.Equal(4, change.Line);
        Assert.Equal("class A\n{\n    int a;\n    int c;\n}\n", output.Content);
    }

    [Theory]
    [InlineData("class A\n{\n    // int b;\n    int c;\n}\n")]
    [InlineData("class A\n{\n    // Holds the running total.\n    // Reset on every frame\n    int c;\n}\n")]
    [InlineData("class A\n{\n    int a; // int b;\n    int c; // int d;\n}\n")]
    [InlineData("class A\n{\n    /// var x = 1;\n    /// var y = 2;\n    int c;\n}\n")]
    [InlineData("class A\n{\n    string s = @\"\n// int b;\n// int c;\n\";\n}\n")]
    public async Task LeavesSingleLinesProseTrailingDocAndStringContent(string source)
    {
        FixerOutput output = await Fix(source);

        Assert.Empty(output.Changes);
        Assert.Empty(output.Skips);
        Assert.Equal(source, output.Content);
    }

    [Theory]
    [InlineData("class A\n{\n    int a;\n\n    // int b;\n    // int c;\n\n    int d;\n}\n")]
    [InlineData("class A\n{\n    int a;\n\n    // int b;\n    // int c;\n\n\n\n    int d;\n}\n")]
    [InlineData("class A\n{\n    int a;\n    // int b;\n    // int c;\n\n\n    int d;\n}\n")]
    public async Task LeavesOneBlankLineWhereARunWasRemoved(string source)
    {
        FixerOutput output = await Fix(source);

        Assert.Equal("class A\n{\n    int a;\n\n    int d;\n}\n", output.Content);
    }

    [Fact]
    public async Task KeepsCrlfLineEndings()
    {
        const string source = "class A\r\n{\r\n    // int b;\r\n    // int c;\r\n    int d;\r\n}\r\n";

        FixerOutput output = await Fix(source);

        Assert.Equal("class A\r\n{\r\n    int d;\r\n}\r\n", output.Content);
    }

    [Theory]
    [InlineData("class A\n{\n#if UNITY_EDITOR\n    // int b;\n    // int c;\n#endif\n}\n")]
    [InlineData("class A\n{\n#if false\n    // int b;\n    // int c;\n#endif\n}\n")]
    [InlineData("class A\n{\n#if DEBUG\n    int x;\n#else\n    // int b;\n    // int c;\n#endif\n}\n")]
    public async Task SkipsRunsInsideConditionalBlocks(string source)
    {
        FixerOutput output = await Fix(source);

        Assert.Empty(output.Changes);
        FixSkip skip = Assert.Single(output.Skips);
        Assert.Contains("conditional compilation", skip.Reason);
        Assert.Equal(source, output.Content);
    }

    [Theory]
    [InlineData("class A\n{\n    /// <summary>Total.</summary>\n    // int b;\n    // int c;\n    int d;\n}\n")]
    [InlineData("class A\n{\n    // int b;\n    // int c;\n    /// <summary>Total.</summary>\n    int d;\n}\n")]
    [InlineData("class A\n{\n    /** <summary>Total.</summary> */\n    // int b;\n    // int c;\n    int d;\n}\n")]
    public async Task SkipsRunsNextToDocumentationComments(string source)
    {
        FixerOutput output = await Fix(source);

        Assert.Empty(output.Changes);
        FixSkip skip = Assert.Single(output.Skips);
        Assert.Contains("documentation comment", skip.Reason);
        Assert.Equal(source, output.Content);
    }

    [Theory]
    [InlineData("class A\n{\n    /*\n    int b;\n    int c;\n    */\n}\n")]
    [InlineData("class A\n{\n    /* int b;\n       int c; */\n}\n")]
    [InlineData("class A\n{\n    // int b;\n    /* int c; */\n}\n")]
    public async Task SkipsRunsInBlockComments(string source)
    {
        FixerOutput output = await Fix(source);

        Assert.Empty(output.Changes);
        FixSkip skip = Assert.Single(output.Skips);
        Assert.Contains("block comment", skip.Reason);
        Assert.Equal(source, output.Content);
    }

    [Theory]
    [InlineData("class A\n{\n    // int b;\n    // }\n    int c;\n    // else Run();\n    // {\n}\n")]
    [InlineData("class A\n{\n    /*\n    int b;\n    int c;\n    */\n    int d;\n    //// int e;\n    //// int f;\n}\n")]
    [InlineData("class A\n{\n    int a; /* note\n    int b; */ int c;\n    // int d;\n    // int e;\n}\n")]
    public async Task ReportsTheSameRunsAsThePreCheck(string source)
    {
        FixerOutput output = await Fix(source);

        IEnumerable<int> fixerLines = output.Changes.Select(c => c.Line)
            .Concat(output.Skips.Select(s => s.Line))
            .Order();
        Assert.Equal(PreCheckLines(source), fixerLines);
    }

    [Fact]
    public async Task SecondRunChangesNothing_AndLeavesNoPreCheckHit()
    {
        const string source = "class A\n{\n    // int a;\n    // int b;\n\n    int c;\n    // int d;\n    // int e;\n}\n";

        FixerOutput first = await Fix(source);
        FixerOutput second = await Fix(first.Content);

        Assert.Equal(2, first.Changes.Count);
        Assert.Empty(second.Changes);
        Assert.Equal(first.Content, second.Content);
        Assert.Empty(PreCheckLines(first.Content));
    }

    [Fact]
    public async Task FixEngineAcceptsTheFix()
    {
        string path = Path.Combine(Path.GetTempPath(), $"csa-comment-{Guid.NewGuid():N}.cs");
        await File.WriteAllTextAsync(path, "public class Sample\n{\n    // int a;\n    // int b;\n    public int C;\n}\n");
        try
        {
            FileFix fix = Assert.Single(
                await new FixEngine(FixerRegistry.CreateDefault()).PlanAsync(new[] { path }));

            Assert.Null(fix.Error);
            Assert.Equal(CommentedOutCodeFixer.Rule, Assert.Single(fix.Changes).RuleId);
        }
        finally
        {
            File.Delete(path);
        }
    }
}
