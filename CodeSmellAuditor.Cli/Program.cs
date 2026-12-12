using System.Text;
using CodeSmellAuditor.Cli;
using Spectre.Console;

Console.OutputEncoding = Encoding.UTF8;

AnsiConsole.Write(new FigletText("CodeSmellAuditor").Color(Color.DeepSkyBlue1));
AnsiConsole.MarkupLine("[bold grey]Local C# audit utility[/]\n");

Environment.ExitCode = await CliApplication.RunAsync(args, AnsiConsole.Console);
