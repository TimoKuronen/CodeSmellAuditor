using CodeSmellAuditor.Core;
using Xunit;

namespace CodeSmellAuditor.Tests;

public class PreCheckSnapshotTests
{
    [Theory]
    [InlineData("InventorySync", null)]
    [InlineData("InvoiceFormatter", null)]
    [InlineData("OrderProcessor", null)]
    [InlineData("PlayerHealth", "Unity")]
    [InlineData("ReportCatalog", null)]
    [InlineData("SampleService", null)]
    public void Findings(string fixture, string? stackName)
    {
        string path = Path.Combine(AppContext.BaseDirectory, "Fixtures", $"{fixture}.cs");
        var file = new SourceFile(path, File.ReadAllText(path));

        IEnumerable<string> findings = SourcePreChecks.Run(file, stackName)
            .Select(f => $"{f.Id} {f.Check} line {f.Line}\n  {f.Message}\n  {f.Evidence}");

        Snapshot.Matches($"pre-checks-{fixture}", string.Join("\n", findings));
    }
}
