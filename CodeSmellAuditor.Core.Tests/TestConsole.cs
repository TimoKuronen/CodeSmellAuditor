using Spectre.Console;

namespace CodeSmellAuditor.Core.Tests;

/// <summary>
/// Spectre console that renders to a writer. The interactive form runs live displays such as the
/// status spinner the way a terminal does.
/// </summary>
internal static class TestConsole
{
    public static IAnsiConsole Create(TextWriter writer, bool interactive = false)
    {
        IAnsiConsole console = AnsiConsole.Create(new AnsiConsoleSettings
        {
            Ansi = interactive ? AnsiSupport.Yes : AnsiSupport.No,
            Interactive = interactive ? InteractionSupport.Yes : InteractionSupport.No,
            Out = new AnsiConsoleOutput(writer)
        });
        console.Profile.Width = 200;
        return console;
    }
}
