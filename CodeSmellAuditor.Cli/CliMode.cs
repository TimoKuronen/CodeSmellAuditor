namespace CodeSmellAuditor.Cli;

/// <summary>
/// Command selected on the command line; batch runs when none is given.
/// </summary>
public enum CliMode
{
    Batch,
    Sniff,
    SniffSystem,
    Fix
}
