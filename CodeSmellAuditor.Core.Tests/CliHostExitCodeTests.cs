using CodeSmellAuditor.Cli;
using CodeSmellAuditor.Fix;
using CodeSmellAuditor.Infrastructure;
using Xunit;

namespace CodeSmellAuditor.Core.Tests;

public sealed class CliHostExitCodeTests : IDisposable
{
    private const string CleanSource = "public class Sample { }\n";
    private const string FixableSource = "public class Sample\n{\n    private int Count;\n    public int Read() => Count;\n}\n";

    private readonly string _folder = Directory.CreateTempSubdirectory("codesmell-cli-").FullName;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    [Theory]
    [InlineData(CleanSource, "--non-interactive", 0)]
    [InlineData(FixableSource, "--dry-run", 1)]
    [InlineData(FixableSource, "--non-interactive", 1)]
    public async Task Fix_WithoutYes_LeavesFileUnchanged(string source, string flag, int expected)
    {
        string path = Write(source);

        int exitCode = await RunFixAsync("fix", path, flag);

        Assert.Equal(expected, exitCode);
        Assert.Equal(source, File.ReadAllText(path));
    }

    [Fact]
    public async Task Fix_WithYes_WritesAndReturnsZero()
    {
        string path = Write(FixableSource);

        int exitCode = await RunFixAsync("fix", path, "--yes");

        Assert.Equal(0, exitCode);
        Assert.Contains("private int count;", File.ReadAllText(path));
    }

    [Fact]
    public async Task Fix_UnwritableFile_WritesTheOthersAndReturnsOne()
    {
        string locked = Write(FixableSource);
        string open = Path.Combine(_folder, "Other.cs");
        File.WriteAllText(open, FixableSource.Replace("Sample", "Other", StringComparison.Ordinal));
        File.SetAttributes(locked, FileAttributes.ReadOnly);

        try
        {
            int exitCode = await RunFixAsync("fix", locked, open, "--yes");

            Assert.Equal(1, exitCode);
            Assert.Contains("private int count;", File.ReadAllText(open));
            Assert.Contains("private int Count;", File.ReadAllText(locked));
        }
        finally
        {
            foreach (string file in new[] { locked, locked + ".bak" }.Where(File.Exists))
            {
                File.SetAttributes(file, FileAttributes.Normal);
            }
        }
    }

    [Fact]
    public async Task Fix_Cancelled_WritesNothing()
    {
        string path = Write(FixableSource);
        var host = new CliFixHost(new FixEngine(FixerRegistry.CreateDefault()), TestConsole.Create(new StringWriter()));

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => host.RunAsync(CliArgs.Parse(["fix", path, "--yes"]), new CancellationToken(canceled: true)));

        Assert.Equal(FixableSource, File.ReadAllText(path));
    }

    [Fact]
    public async Task Fix_RejectedFixer_WritesAcceptedFixesAndReturnsTwo()
    {
        string path = Write(FixableSource);

        int exitCode = await new CliFixHost(new FixEngine([new PrivateFieldNamingFixer(), new ThrowingFixer()]), TestConsole.Create(new StringWriter()))
            .RunAsync(CliArgs.Parse(["fix", path, "--yes"]));

        Assert.Equal(2, exitCode);
        Assert.Contains("private int count;", File.ReadAllText(path));
    }

    [Theory]
    [InlineData(AuditOutcome.Passed, 0)]
    [InlineData(AuditOutcome.ReviewRequired, 1)]
    [InlineData(AuditOutcome.Failed, 2)]
    public async Task Audit_MapsOutcomeToExitCodeInEveryMode(AuditOutcome outcome, int expected)
    {
        string rules = CreateFolder("Rules");
        string architecture = CreateFolder(Path.Combine("Rules", "Architecture"));
        string targets = CreateFolder("Targets");
        File.WriteAllText(Path.Combine(rules, "rule.mdc"), "Use interfaces.");
        File.WriteAllText(Path.Combine(architecture, "arch.mdc"), "Respect layers.");
        string first = Path.Combine(targets, "A.cs");
        string second = Path.Combine(targets, "B.cs");
        File.WriteAllText(first, "public class A { }\n");
        File.WriteAllText(second, "public class B { }\n");
        var host = new CliAuditHost(
            TestAudit.Engine(new FixedOutcomeOrchestrator(outcome)),
            new RuleSetLoader(new MarkdownRuleRepository()),
            new FileSystemSourceFiles(),
            TestConsole.Create(new StringWriter()));

        AuditRunResult batch = await host.RunAsync(rules, targets);
        AuditRunResult sniff = await host.RunSniffAsync(rules, [first]);
        AuditRunResult system = await host.RunSniffSystemAsync(rules, [first, second], manifestPath: null);

        Assert.Equal((expected, expected, expected), (batch.ExitCode, sniff.ExitCode, system.ExitCode));
        Assert.Equal((2, 1, 1), (batch.FileResults.Count, sniff.FileResults.Count, system.FileResults.Count));
    }

    private static Task<int> RunFixAsync(params string[] args) =>
        new CliFixHost(new FixEngine(FixerRegistry.CreateDefault()), TestConsole.Create(new StringWriter())).RunAsync(CliArgs.Parse(args));

    private string Write(string source)
    {
        string path = Path.Combine(_folder, "Sample.cs");
        File.WriteAllText(path, source);
        return path;
    }

    private string CreateFolder(string name) => Directory.CreateDirectory(Path.Combine(_folder, name)).FullName;

    private sealed class ThrowingFixer : IStyleFixer
    {
        public string RuleId => "throwing";

        public Task<FixerOutput> FixAsync(FixInput input, CancellationToken cancellationToken) =>
            throw new InvalidOperationException("Fixer failed.");
    }

    private sealed class FixedOutcomeOrchestrator(AuditOutcome outcome) : IAiOrchestrator
    {
        public Task<AuditReport> AnalyzeCodeAsync(
            SourceFile file,
            IEnumerable<AuditRule> rules,
            Action<string> onTokenReceived,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(CreateReport(file.FilePath));

        public Task<AuditReport> AnalyzeSystemAsync(
            IReadOnlyList<SourceFile> files,
            string? manifestText,
            IEnumerable<AuditRule> rules,
            Action<string> onTokenReceived,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(CreateReport(SystemAuditIdentity.ReportBaseName));

        private AuditReport CreateReport(string path) => outcome switch
        {
            AuditOutcome.Passed => new AuditReport(path, "Status: COMPLIANT"),
            AuditOutcome.ReviewRequired => new AuditReport(path, "Status: REVIEW REQUIRED"),
            _ => AuditReport.ToolFailure(path, "# Local Engine Failure")
        };
    }
}
