using OneDriveFolderRestore.Core.Planning;

namespace OneDriveFolderRestore.Core.Execution;

public enum OutcomeKind
{
    Copied,
    CopiedRenamed,
    AlreadyPresentIdentical,
    SkippedConflict,
    SkippedCloudOnly,
    SkippedIgnored,
    Failed,
}

public enum FailureReason
{
    None,
    SourceMissing,
    DownloadFailed,
    StillCloudOnlyAfterDownload,
    HashMismatch,
    SourceChangedDuringCopy,
    IoError,
    AccessDenied,
}

public sealed record CopyOutcome(
    PlanItem Item,
    OutcomeKind Kind,
    string? WrittenPath,
    string? SourceSha256,
    string? DestinationSha256,
    bool Downloaded,
    FailureReason Failure = FailureReason.None,
    string? Error = null);

public sealed record CopyProgress(int Done, int Total, long BytesDone, long BytesTotal, string CurrentFile);

public sealed record ExecutionResult(IReadOnlyList<CopyOutcome> Outcomes, string? JournalPath, bool Cancelled)
{
    public int Count(OutcomeKind kind) => Outcomes.Count(o => o.Kind == kind);

    public bool HasFailures => Outcomes.Any(o => o.Kind == OutcomeKind.Failed);
}
