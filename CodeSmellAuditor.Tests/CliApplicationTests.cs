using CodeSmellAuditor.Cli;
using Xunit;

namespace CodeSmellAuditor.Tests;

public sealed class CliApplicationTests : IDisposable
{
    private readonly TempDirectory _folder = new("codesmell-app-");

    public void Dispose() => _folder.Dispose();

    [Fact]
    public async Task Run_InvalidArguments_ReturnsTwoAndPrintsTheMessage()
    {
        var output = new StringWriter();

        int exitCode = await CliApplication.RunAsync(["--bogus"], TestConsole.Create(output));

        Assert.Equal(2, exitCode);
        Assert.Contains("Unknown option '--bogus'", output.ToString());
    }

    [Fact]
    public async Task Run_MissingRulesFolder_ReturnsTwoWithoutWaiting()
    {
        var output = new StringWriter();

        int exitCode = await CliApplication.RunAsync(["--storage", _folder.Root, "--non-interactive"], TestConsole.Create(output));

        Assert.Equal(2, exitCode);
        Assert.Contains("Rules folder not found", output.ToString());
    }

    [Fact]
    public async Task Run_MissingTargetsFolder_ReturnsTwoWithoutWaiting()
    {
        _folder.CreateFolder("Rules");
        var output = new StringWriter();

        int exitCode = await CliApplication.RunAsync(["--storage", _folder.Root, "--non-interactive"], TestConsole.Create(output));

        Assert.Equal(2, exitCode);
        Assert.Contains("Targets folder not found", output.ToString());
    }
}
