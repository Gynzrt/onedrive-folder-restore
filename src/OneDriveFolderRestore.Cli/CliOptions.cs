using OneDriveFolderRestore.Core.Environment;
using OneDriveFolderRestore.Core.Planning;
using OneDriveFolderRestore.Core.Text;

namespace OneDriveFolderRestore.Cli;

internal enum Command
{
    Help,
    Scan,
    Plan,
    Copy,
}

internal sealed record CliOptions
{
    public Command Command { get; init; } = Command.Help;

    public Language Language { get; init; } = LanguageDetection.Parse(null);

    public HashSet<KnownFolderKind>? Folders { get; init; }

    public string? Source { get; init; }

    public string? Destination { get; init; }

    public ConflictPolicy Conflicts { get; init; } = ConflictPolicy.KeepBoth;

    public bool DownloadCloudOnly { get; init; }

    public bool ListFiles { get; init; }

    public bool AssumeYes { get; init; }

    public static CliOptions Parse(IReadOnlyList<string> args)
    {
        if (args.Count == 0)
        {
            return new CliOptions();
        }

        var command = args[0].ToLowerInvariant() switch
        {
            "scan" => Command.Scan,
            "plan" or "dry-run" => Command.Plan,
            "copy" => Command.Copy,
            "help" or "-h" or "--help" or "/?" => Command.Help,
            _ => throw new CliUsageException($"Unknown command: {args[0]}"),
        };

        var options = new CliOptions { Command = command };
        for (var i = 1; i < args.Count; i++)
        {
            var arg = args[i];
            string Value() => i + 1 < args.Count ? args[++i] : throw new CliUsageException($"Missing value for {arg}");
            options = arg.ToLowerInvariant() switch
            {
                "--lang" => options with { Language = LanguageDetection.Parse(Value()) },
                "--folder" or "--folders" => options with { Folders = ParseFolders(Value()) },
                "--source" => options with { Source = Value() },
                "--dest" or "--destination" => options with { Destination = Value() },
                "--conflict" => options with { Conflicts = ParseConflict(Value()) },
                "--download-cloud-files" => options with { DownloadCloudOnly = true },
                "--list" => options with { ListFiles = true },
                "--yes" or "-y" => options with { AssumeYes = true },
                _ => throw new CliUsageException($"Unknown option: {arg}"),
            };
        }

        if ((options.Source is null) != (options.Destination is null))
        {
            throw new CliUsageException("--source and --dest must be used together");
        }

        if (options.Source is not null && options.Folders is not null)
        {
            throw new CliUsageException("--folder cannot be combined with --source/--dest");
        }

        return options;
    }

    private static HashSet<KnownFolderKind> ParseFolders(string value) =>
        value.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(v => Enum.TryParse<KnownFolderKind>(v, ignoreCase: true, out var kind)
                ? kind
                : throw new CliUsageException($"Unknown folder: {v} (use Desktop, Documents, Pictures, Music, Videos)"))
            .ToHashSet();

    private static ConflictPolicy ParseConflict(string value) => value.ToLowerInvariant() switch
    {
        "keep-both" or "keepboth" or "rename" => ConflictPolicy.KeepBoth,
        "skip" => ConflictPolicy.Skip,
        _ => throw new CliUsageException($"Unknown conflict policy: {value} (use keep-both or skip)"),
    };
}

internal sealed class CliUsageException(string message) : Exception(message);
