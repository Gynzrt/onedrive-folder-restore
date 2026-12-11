using OneDriveFolderRestore.Core.Discovery;
using OneDriveFolderRestore.Core.IO;

namespace OneDriveFolderRestore.Core.Scanning;

/// <summary>
/// Read-only scan. Only file metadata is read, so cloud-only files are counted but never downloaded,
/// and nothing is written anywhere.
/// </summary>
public sealed class FolderScanner(IFileSystem fileSystem)
{
    private static readonly HashSet<string> SystemFileNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "desktop.ini",
        "thumbs.db",
        ".849C9593-D756-4E56-8D6E-42412F2A707B", // OneDrive root marker file
    };

    public FolderScan Scan(FolderPair folder, CancellationToken cancellationToken = default)
    {
        var files = new List<ScannedFile>();
        var skipped = new List<SkippedDirectory>();
        if (!fileSystem.DirectoryExists(folder.SourcePath))
        {
            return new FolderScan(folder, files, skipped);
        }

        foreach (var entry in fileSystem.EnumerateFiles(folder.SourcePath, (p, r) => skipped.Add(new SkippedDirectory(p, r))))
        {
            cancellationToken.ThrowIfCancellationRequested();
            var relative = Path.GetRelativePath(folder.SourcePath, entry.FullPath);
            var destination = Path.Combine(folder.DestinationPath, relative);
            files.Add(new ScannedFile(entry, relative, destination, ClassifyDestination(entry, destination), Classify(entry)));
        }

        files.Sort((a, b) => string.Compare(a.RelativePath, b.RelativePath, StringComparison.OrdinalIgnoreCase));
        return new FolderScan(folder, files, skipped);
    }

    internal static IgnoreReason Classify(FileEntry entry)
    {
        var name = Path.GetFileName(entry.FullPath);
        if (SystemFileNames.Contains(name))
        {
            return IgnoreReason.SystemFile;
        }

        if (name.StartsWith("~$", StringComparison.Ordinal))
        {
            return IgnoreReason.OfficeLockFile;
        }

        if (name.EndsWith(PhysicalFileSystem.TemporarySuffix, StringComparison.OrdinalIgnoreCase))
        {
            return IgnoreReason.ToolTemporaryFile;
        }

        return IgnoreReason.None;
    }

    private DestinationStatus ClassifyDestination(FileEntry source, string destination)
    {
        var existing = fileSystem.TryGetFile(destination);
        if (existing is null)
        {
            return fileSystem.DirectoryExists(destination) ? DestinationStatus.ExistsAsDirectory : DestinationStatus.Missing;
        }

        if (existing.IsCloudOnly)
        {
            return DestinationStatus.ExistsCloudOnly;
        }

        return existing.Length == source.Length ? DestinationStatus.ExistsSameSize : DestinationStatus.ExistsDifferentSize;
    }
}
