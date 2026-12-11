using System.Text.Encodings.Web;
using System.Text.Json;
using OneDriveFolderRestore.Core.Planning;

namespace OneDriveFolderRestore.Core.Execution;

/// <summary>
/// One JSON object per line, flushed to disk after every entry so the log survives a crash or power cut.
/// </summary>
public sealed class JsonLinesJournal : IJournal
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    private readonly FileStream stream;
    private readonly StreamWriter writer;

    public JsonLinesJournal(string path)
    {
        Path = path;
        Directory.CreateDirectory(System.IO.Path.GetDirectoryName(path)!);
        stream = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.Read);
        writer = new StreamWriter(stream) { AutoFlush = false };
    }

    public string? Path { get; }

    public static string DefaultDirectory => System.IO.Path.Combine(
        System.Environment.GetFolderPath(System.Environment.SpecialFolder.LocalApplicationData),
        "OneDriveFolderRestore",
        "logs");

    public static JsonLinesJournal CreateInDefaultDirectory()
    {
        var name = $"run-{DateTime.Now:yyyyMMdd-HHmmss}-{Guid.NewGuid().ToString("N")[..6]}.jsonl";
        return new JsonLinesJournal(System.IO.Path.Combine(DefaultDirectory, name));
    }

    public void RunStarted(CopyPlan plan) => Write(new
    {
        @event = "run-started",
        timeUtc = DateTime.UtcNow,
        tool = typeof(JsonLinesJournal).Assembly.GetName().Version?.ToString(),
        conflicts = plan.Options.Conflicts.ToString(),
        downloadCloudOnly = plan.Options.DownloadCloudOnlyFiles,
        folders = plan.Scans.Select(s => new { s.Folder.Label, source = s.Folder.SourcePath, destination = s.Folder.DestinationPath }),
        plannedCopies = plan.CopyCount,
        plannedBytes = plan.CopyBytes,
    });

    public void Record(CopyOutcome outcome) => Write(new
    {
        @event = "file",
        timeUtc = DateTime.UtcNow,
        outcome = outcome.Kind.ToString(),
        source = outcome.Item.File.Source.FullPath,
        destination = outcome.WrittenPath,
        size = outcome.Item.File.Source.Length,
        sourceSha256 = outcome.SourceSha256,
        destinationSha256 = outcome.DestinationSha256,
        downloaded = outcome.Downloaded,
        failure = outcome.Failure == FailureReason.None ? null : outcome.Failure.ToString(),
        error = outcome.Error,
    });

    public void RunFinished(ExecutionResult result) => Write(new
    {
        @event = "run-finished",
        timeUtc = DateTime.UtcNow,
        cancelled = result.Cancelled,
        counts = Enum.GetValues<OutcomeKind>().ToDictionary(k => k.ToString(), result.Count),
    });

    public void Dispose()
    {
        writer.Dispose();
        stream.Dispose();
    }

    private void Write(object entry)
    {
        writer.WriteLine(JsonSerializer.Serialize(entry, JsonOptions));
        writer.Flush();
        stream.Flush(flushToDisk: true);
    }
}
