namespace CodeSmellAuditor.Cli;

/// <summary>
/// Parsed command line. Invalid combinations throw <see cref="ArgumentException"/> with a printable message.
/// </summary>
public sealed record CliArgs(
    CliMode Mode,
    IReadOnlyList<string> SniffPaths,
    string? Model = null,
    string? Storage = null,
    bool NonInteractive = false,
    string? Manifest = null,
    string? Stack = null,
    bool Yes = false,
    bool DryRun = false,
    IReadOnlyList<string>? FixPaths = null)
{
    public static CliArgs Parse(string[] args)
    {
        (Options options, List<string> positional) = ReadOptions(args);

        string? command = positional.Count > 0 ? positional[0] : null;
        bool isFix = IsCommand(command, "fix");
        if ((options.Yes || options.DryRun) && !isFix)
        {
            throw new ArgumentException("--yes and --dry-run are only valid with fix.");
        }

        if (isFix)
        {
            return ForFix(options, positional);
        }

        if (command is null)
        {
            RejectManifest(options);
            return new CliArgs(CliMode.Batch, Array.Empty<string>(), options.Model, options.Storage, options.NonInteractive, Stack: options.Stack);
        }

        if (IsCommand(command, "sniff"))
        {
            RejectManifest(options);
            IReadOnlyList<string> sniffPaths = ParseCsPaths(positional, minCount: 1, commandName: "sniff");
            return new CliArgs(CliMode.Sniff, sniffPaths, options.Model, options.Storage, options.NonInteractive, Stack: options.Stack);
        }

        if (IsCommand(command, "sniff-system"))
        {
            IReadOnlyList<string> systemPaths = ParseCsPaths(positional, minCount: 2, commandName: "sniff-system");
            return new CliArgs(CliMode.SniffSystem, systemPaths, options.Model, options.Storage, options.NonInteractive, options.Manifest, options.Stack);
        }

        throw new ArgumentException(
            $"Unknown command '{command}'. Use no args for Targets batch, sniff <path.cs> [...], sniff-system <path.cs> <path.cs> [...], or fix <path> [...].");
    }

    private sealed record Options(
        string? Model,
        string? Storage,
        string? Manifest,
        string? Stack,
        bool NonInteractive,
        bool Yes,
        bool DryRun);

    private static (Options Options, List<string> Positional) ReadOptions(string[] args)
    {
        string? model = null;
        string? storage = null;
        string? manifest = null;
        string? stack = null;
        bool nonInteractive = false;
        bool yes = false;
        bool dryRun = false;
        var positional = new List<string>();

        for (int i = 0; i < args.Length; i++)
        {
            string token = args[i];
            switch (token.ToLowerInvariant())
            {
                case "--model":
                    model = RequireOptionValue(args, ref i, "--model");
                    break;
                case "--storage":
                    storage = RequireOptionValue(args, ref i, "--storage");
                    break;
                case "--manifest":
                    manifest = RequireOptionValue(args, ref i, "--manifest");
                    break;
                case "--stack":
                    stack = RequireOptionValue(args, ref i, "--stack");
                    break;
                case "--non-interactive":
                    nonInteractive = true;
                    break;
                case "--yes":
                    yes = true;
                    break;
                case "--dry-run":
                    dryRun = true;
                    break;
                default:
                    if (token.StartsWith('-'))
                    {
                        throw new ArgumentException(
                            $"Unknown option '{token}'. Supported: --model, --storage, --manifest, --stack, --non-interactive, --yes, --dry-run.");
                    }

                    positional.Add(token);
                    break;
            }
        }

        return (new Options(model, storage, manifest, stack, nonInteractive, yes, dryRun), positional);
    }

    private static CliArgs ForFix(Options options, List<string> positional)
    {
        if (options.Yes && options.DryRun)
        {
            throw new ArgumentException("--yes and --dry-run cannot be combined.");
        }

        if (positional.Count < 2)
        {
            throw new ArgumentException("fix requires at least one .cs file or folder path.");
        }

        IReadOnlyList<string> fixPaths = positional.Skip(1).Select(p => p.Trim().Trim('"')).ToList();
        return new CliArgs(
            CliMode.Fix, Array.Empty<string>(), options.Model, options.Storage, options.NonInteractive,
            Stack: options.Stack, Yes: options.Yes, DryRun: options.DryRun, FixPaths: fixPaths);
    }

    private static bool IsCommand(string? token, string name) =>
        string.Equals(token, name, StringComparison.OrdinalIgnoreCase);

    private static void RejectManifest(Options options)
    {
        if (!string.IsNullOrWhiteSpace(options.Manifest))
        {
            throw new ArgumentException("--manifest is only valid with sniff-system.");
        }
    }

    private static IReadOnlyList<string> ParseCsPaths(List<string> positional, int minCount, string commandName)
    {
        if (positional.Count < minCount + 1)
        {
            throw new ArgumentException(
                minCount == 1
                    ? $"{commandName} requires at least one path to a .cs file."
                    : $"{commandName} requires at least two paths to .cs files.");
        }

        var paths = new List<string>();
        for (int i = 1; i < positional.Count; i++)
        {
            string path = positional[i].Trim().Trim('"');
            if (string.IsNullOrWhiteSpace(path))
            {
                throw new ArgumentException($"{commandName} path arguments must not be empty.");
            }

            if (!path.EndsWith(".cs", StringComparison.OrdinalIgnoreCase))
            {
                throw new ArgumentException($"{commandName} path must be a .cs file: {path}");
            }

            paths.Add(path);
        }

        return paths;
    }

    private static string RequireOptionValue(string[] args, ref int index, string optionName)
    {
        if (index + 1 >= args.Length || args[index + 1].StartsWith('-'))
        {
            throw new ArgumentException($"{optionName} requires a value.");
        }

        index++;
        string value = args[index].Trim().Trim('"');
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new ArgumentException($"{optionName} requires a value.");
        }

        return value;
    }
}
