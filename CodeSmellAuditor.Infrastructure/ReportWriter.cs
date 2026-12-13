using System.Globalization;
using System.Text;
using CodeSmellAuditor.Core;

namespace CodeSmellAuditor.Infrastructure;

/// <summary>
/// Writes <c>{name}_{timestamp}_Critique.md</c> and its sidecar, creating the folder when needed.
/// A second report of the same name within one second gets a counter after the timestamp.
/// </summary>
public sealed class ReportWriter : IReportWriter
{
    private readonly TimeProvider _timeProvider;

    public ReportWriter(TimeProvider timeProvider)
    {
        _timeProvider = timeProvider;
    }

    public async Task<string> WriteAsync(ReportDocument document)
    {
        Directory.CreateDirectory(document.Directory);
        DateTimeOffset now = _timeProvider.GetLocalNow();

        var text = new StringBuilder();
        text.AppendLine("---");
        text.AppendLine(CultureInfo.InvariantCulture, $"TargetFile: {document.TargetLabel}");
        text.AppendLine(CultureInfo.InvariantCulture, $"AuditDate: {now:yyyy-MM-dd HH:mm:ss}");
        text.AppendLine("Tags: [code-smell-audit]");
        text.AppendLine("---");
        text.AppendLine();
        text.AppendLine(document.Body);

        string reportPath = await CreateReportAsync(document, now, text.ToString());

        await File.WriteAllTextAsync(
            AuditSummaryFormatter.GetSummaryPath(reportPath),
            document.BuildSummaryJson(Path.GetFileName(reportPath)),
            new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));

        return reportPath;
    }

    private static async Task<string> CreateReportAsync(ReportDocument document, DateTimeOffset now, string text)
    {
        string name = Path.GetFileNameWithoutExtension(document.BaseFileName);
        string stamp = now.ToString("yyyyMMdd_HHmmss", CultureInfo.InvariantCulture);

        for (int attempt = 1; ; attempt++)
        {
            string counter = attempt == 1 ? string.Empty : string.Create(CultureInfo.InvariantCulture, $"_{attempt}");
            string path = Path.Combine(document.Directory, $"{name}_{stamp}{counter}_Critique.md");

            try
            {
                // CreateNew claims the name, so a report written meanwhile is never replaced.
                await using var stream = new FileStream(path, FileMode.CreateNew, FileAccess.Write);
                await using var writer = new StreamWriter(stream, Encoding.UTF8);
                await writer.WriteAsync(text);
                return path;
            }
            catch (IOException) when (File.Exists(path))
            {
                continue;
            }
        }
    }
}
