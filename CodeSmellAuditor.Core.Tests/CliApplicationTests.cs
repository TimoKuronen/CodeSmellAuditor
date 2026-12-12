using CodeSmellAuditor.Cli;
using Xunit;

namespace CodeSmellAuditor.Core.Tests;

public sealed class CliApplicationTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("codesmell-app-").FullName;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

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

        int exitCode = await CliApplication.RunAsync(["--storage", _folder, "--non-interactive"], TestConsole.Create(output));

        Assert.Equal(2, exitCode);
        Assert.Contains("Rules folder not found", output.ToString());
    }

    [Fact]
    public async Task Run_MissingTargetsFolder_ReturnsTwoWithoutWaiting()
    {
        Directory.CreateDirectory(Path.Combine(_folder, "Rules"));
        var output = new StringWriter();

        int exitCode = await CliApplication.RunAsync(["--storage", _folder, "--non-interactive"], TestConsole.Create(output));

        Assert.Equal(2, exitCode);
        Assert.Contains("Targets folder not found", output.ToString());
    }
}
