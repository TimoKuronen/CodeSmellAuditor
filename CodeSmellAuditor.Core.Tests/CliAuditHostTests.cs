using CodeSmellAuditor.Cli;
using CodeSmellAuditor.Infrastructure;
using Xunit;

namespace CodeSmellAuditor.Core.Tests;

public sealed class CliAuditHostTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("codesmell-host-[a]-").FullName;
    private readonly StringWriter _output = new();
    private readonly string _rules;

    public CliAuditHostTests()
    {
        _rules = Directory.CreateDirectory(Path.Combine(_folder, "Rules")).FullName;
        string architecture = Directory.CreateDirectory(Path.Combine(_rules, "Architecture")).FullName;
        File.WriteAllText(Path.Combine(_rules, "rule[b].mdc"), "Use interfaces.");
        File.WriteAllText(Path.Combine(architecture, "arch[b].mdc"), "Respect layers.");
    }

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    [Fact]
    public async Task Sniff_PathsWithMarkupCharacters_ArePrintedVerbatim()
    {
        CliAuditHost host = CreateHost(new ScriptedOrchestrator("Status: COMPLIANT"));

        AuditRunResult result = await host.RunSniffAsync(_rules, [Write("First[c].cs")]);

        AssertPrinted("rule[b].mdc", "AUDIT: First[c].cs", result.FileResults[0].ReportPath);
    }

    [Fact]
    public async Task SniffSystem_PathsWithMarkupCharacters_ArePrintedVerbatim()
    {
        CliAuditHost host = CreateHost(new ScriptedOrchestrator("Status: COMPLIANT"));

        AuditRunResult result = await host.RunSniffSystemAsync(_rules, [Write("First[c].cs"), Write("Second.cs")], manifestPath: null);

        Assert.Equal(0, result.ExitCode);
        AssertPrinted("arch[b].mdc", "SYSTEM AUDIT: First[c].cs, Second.cs", result.FileResults[0].ReportPath);
    }

    [Fact]
    public async Task Sniff_StopsSpinnerBeforeStreaming()
    {
        CliAuditHost host = CreateHost(new ScriptedOrchestrator("Status: ", "COMPLIANT"), interactive: true);

        await host.RunSniffAsync(_rules, [Write("First.cs")]);

        Assert.Contains("Status: COMPLIANT", _output.ToString());
    }

    [Fact]
    public async Task Sniff_Cancelled_StopsBeforeTheNextFile()
    {
        using var cancellation = new CancellationTokenSource();
        var orchestrator = new ScriptedOrchestrator("Status: COMPLIANT") { OnCall = cancellation.Cancel };
        CliAuditHost host = CreateHost(orchestrator);

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => host.RunSniffAsync(_rules, [Write("First.cs"), Write("Second.cs")], cancellationToken: cancellation.Token));

        Assert.Equal(1, orchestrator.Calls);
        Assert.False(Directory.Exists(Path.Combine(_folder, "Reports")));
    }

    private CliAuditHost CreateHost(ScriptedOrchestrator orchestrator, bool interactive = false) =>
        new(
            TestAudit.Engine(orchestrator),
            new RuleSetLoader(new MarkdownRuleRepository()),
            new FileSystemSourceFiles(),
            TestConsole.Create(_output, interactive));

    private void AssertPrinted(params string[] expected)
    {
        string unwrapped = _output.ToString().ReplaceLineEndings(string.Empty);
        Assert.All(expected, text => Assert.Contains(text, unwrapped));
    }

    private string Write(string fileName)
    {
        string path = Path.Combine(_folder, fileName);
        File.WriteAllText(path, $"public class {Path.GetFileNameWithoutExtension(fileName).Split('[')[0]} {{ }}\n");
        return path;
    }

    /// <summary>
    /// Streams the given tokens with a pause between them that spans several spinner frames.
    /// </summary>
    private sealed class ScriptedOrchestrator(params string[] tokens) : IAiOrchestrator
    {
        public Action? OnCall { get; init; }

        public int Calls { get; private set; }

        public Task<AuditReport> AnalyzeCodeAsync(
            SourceFile file,
            IEnumerable<AuditRule> rules,
            Action<string> onTokenReceived,
            CancellationToken cancellationToken = default) =>
            StreamAsync(file.FilePath, onTokenReceived);

        public Task<AuditReport> AnalyzeSystemAsync(
            IReadOnlyList<SourceFile> files,
            string? manifestText,
            IEnumerable<AuditRule> rules,
            Action<string> onTokenReceived,
            CancellationToken cancellationToken = default) =>
            StreamAsync(SystemAuditIdentity.ReportBaseName, onTokenReceived);

        private async Task<AuditReport> StreamAsync(string path, Action<string> onTokenReceived)
        {
            Calls++;
            OnCall?.Invoke();
            foreach (string token in tokens)
            {
                onTokenReceived(token);
                await Task.Delay(TimeSpan.FromMilliseconds(400), CancellationToken.None);
            }

            return new AuditReport(path, string.Concat(tokens));
        }
    }
}
