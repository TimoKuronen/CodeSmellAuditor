namespace CodeSmellAuditor.Cli;

/// <summary>
/// Turns the first Ctrl+C into a cancelled token so a run can stop cleanly. A second Ctrl+C ends the
/// process the default way.
/// </summary>
internal sealed class ConsoleCancellation : IDisposable
{
    /// <summary>
    /// Conventional exit code of a process ended by Ctrl+C (128 + SIGINT).
    /// </summary>
    public const int ExitCode = 130;

    private readonly CancellationTokenSource _source = new();

    public ConsoleCancellation()
    {
        Console.CancelKeyPress += OnCancelKeyPress;
    }

    public CancellationToken Token => _source.Token;

    public void Dispose()
    {
        Console.CancelKeyPress -= OnCancelKeyPress;
        _source.Dispose();
    }

    private void OnCancelKeyPress(object? sender, ConsoleCancelEventArgs e)
    {
        e.Cancel = !_source.IsCancellationRequested;
        _source.Cancel();
    }
}
