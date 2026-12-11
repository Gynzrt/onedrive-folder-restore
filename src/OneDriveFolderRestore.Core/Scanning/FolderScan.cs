using OneDriveFolderRestore.Core.Discovery;
using OneDriveFolderRestore.Core.IO;

namespace OneDriveFolderRestore.Core.Scanning;

public enum DestinationStatus
{
    Missing,
    ExistsSameSize,
    ExistsDifferentSize,
    ExistsCloudOnly,
    ExistsAsDirectory,
}

public enum IgnoreReason
{
    None,
    SystemFile,
    OfficeLockFile,
    ToolTemporaryFile,
}

public sealed record ScannedFile(
    FileEntry Source,
    string RelativePath,
    string DestinationPath,
    DestinationStatus Destination,
    IgnoreReason Ignore)
{
    public bool HasConflict => Destination != DestinationStatus.Missing;
}

public sealed record SkippedDirectory(string Path, string Reason);

public sealed record FolderScan(
    FolderPair Folder,
    IReadOnlyList<ScannedFile> Files,
    IReadOnlyList<SkippedDirectory> SkippedDirectories)
{
    public IEnumerable<ScannedFile> Candidates => Files.Where(f => f.Ignore == IgnoreReason.None);

    public int FileCount => Candidates.Count();

    public long TotalBytes => Candidates.Sum(f => f.Source.Length);

    public int CloudOnlyCount => Candidates.Count(f => f.Source.IsCloudOnly);

    public long CloudOnlyBytes => Candidates.Where(f => f.Source.IsCloudOnly).Sum(f => f.Source.Length);

    public int ConflictCount => Candidates.Count(f => f.HasConflict);

    public int IgnoredCount => Files.Count(f => f.Ignore != IgnoreReason.None);
}
