namespace OneDriveFolderRestore.Core.IO;

/// <summary>Metadata of a file, read without touching its content.</summary>
public sealed record FileEntry(
    string FullPath,
    long Length,
    FileAttributes Attributes,
    DateTime CreationTimeUtc,
    DateTime LastWriteTimeUtc)
{
    public bool IsCloudOnly => CloudAttributes.IsContentNotLocal(Attributes);

    public bool IsReparsePoint => (Attributes & FileAttributes.ReparsePoint) != 0
        && !CloudAttributes.IsCloudPlaceholderReparse(Attributes);
}
