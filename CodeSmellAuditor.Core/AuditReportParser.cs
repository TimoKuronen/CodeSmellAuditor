namespace CodeSmellAuditor.Core;

/// <summary>
/// Reads the model verdict from the Status line of a report.
/// </summary>
public static class AuditReportParser
{
    public const string CompliantStatus = "COMPLIANT";
    public const string ReviewRequiredStatus = "REVIEW REQUIRED";

    /// <summary>
    /// Pass/fail from a dedicated Status line only. Missing or unparseable Status fails closed.
    /// </summary>
    public static bool ParsePassStatus(string reportBody) =>
        ParseStatusValue(reportBody) == CompliantStatus;

    /// <summary>
    /// Normalized value of the first Status line, or null when it is missing or not an allowed value.
    /// </summary>
    public static string? ParseStatusValue(string reportBody)
    {
        if (string.IsNullOrWhiteSpace(reportBody))
        {
            return null;
        }

        foreach (string line in reportBody.Split('\n'))
        {
            string trimmed = line.Trim();
            if (!trimmed.StartsWith("Status:", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            string statusValue = trimmed["Status:".Length..].Trim();
            if (statusValue.Equals(ReviewRequiredStatus, StringComparison.OrdinalIgnoreCase))
            {
                return ReviewRequiredStatus;
            }

            if (statusValue.Equals(CompliantStatus, StringComparison.OrdinalIgnoreCase))
            {
                return CompliantStatus;
            }

            // Status line present but not an allowed value: fail closed.
            return null;
        }

        // No Status line (truncated or drifted report): fail closed.
        return null;
    }
}
