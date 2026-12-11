using OneDriveFolderRestore.Core.Scanning;

namespace OneDriveFolderRestore.Core.Planning;

public enum ConflictPolicy
{
    /// <summary>Keep the existing file and copy the OneDrive file next to it under a new name.</summary>
    KeepBoth,

    /// <summary>Keep the existing file and leave the OneDrive file where it is.</summary>
    Skip,
}

public sealed record PlanOptions
{
    public ConflictPolicy Conflicts { get; init; } = ConflictPolicy.KeepBoth;

    /// <summary>Download cloud-only files before copying them. When false they are skipped.</summary>
    public bool DownloadCloudOnlyFiles { get; init; }

    /// <summary>Text added to the name of a renamed copy, e.g. "report (OneDrive).docx".</summary>
    public string RenameLabel { get; init; } = "OneDrive";

    /// <summary>Free space that must remain on the destination drive after copying.</summary>
    public long ReserveBytes { get; init; } = 512L * 1024 * 1024;
}

public enum PlannedAction
{
    Copy,
    CopyRenamed,
    SkipConflict,
    SkipCloudOnly,
    SkipIgnored,
}

/// <param name="TargetPath">Where the copy will be written (may differ from the scanned destination when renamed).</param>
/// <param name="CompareBeforeCopy">
/// The destination exists with the same size. During execution both files are hashed; if identical
/// nothing is copied.
/// </param>
public sealed record PlanItem(ScannedFile File, PlannedAction Action, string? TargetPath, bool CompareBeforeCopy)
{
    public bool WillCopy => Action is PlannedAction.Copy or PlannedAction.CopyRenamed;

    public bool NeedsDownload => WillCopy && File.Source.IsCloudOnly;
}

public enum PlanBlocker
{
    NotEnoughFreeSpace,
    UnsupportedFolder,
}

/// <summary>Space needed versus space free on one drive.</summary>
public sealed record DriveSpace(string Root, long RequiredBytes, long AvailableBytes)
{
    public bool IsEnough(long reserveBytes) => AvailableBytes - RequiredBytes >= reserveBytes;
}

public sealed record CopyPlan(
    PlanOptions Options,
    IReadOnlyList<FolderScan> Scans,
    IReadOnlyList<PlanItem> Items,
    IReadOnlyList<DriveSpace> Drives,
    IReadOnlyList<(PlanBlocker Blocker, string Detail)> Blockers)
{
    public bool CanExecute => Blockers.Count == 0;

    public int CopyCount => Items.Count(i => i.WillCopy);

    public long CopyBytes => Items.Where(i => i.WillCopy).Sum(i => i.File.Source.Length);

    public int DownloadCount => Items.Count(i => i.NeedsDownload);

    public long DownloadBytes => Items.Where(i => i.NeedsDownload).Sum(i => i.File.Source.Length);

    /// <summary>
    /// Files whose name (or a "(OneDrive n)" name) already exists with the same size. The scan reads
    /// no content, so these are compared by SHA-256 during the copy and skipped when identical.
    /// </summary>
    public int CompareFirstCount => Items.Count(i => i.CompareBeforeCopy);

    public int Count(PlannedAction action) => Items.Count(i => i.Action == action);
}
