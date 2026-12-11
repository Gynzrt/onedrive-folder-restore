namespace OneDriveFolderRestore.Core.IO;

/// <summary>
/// File attribute bits used by the Windows Cloud Files API (OneDrive "Files On-Demand").
/// See https://learn.microsoft.com/windows/win32/fileio/file-attribute-constants
/// </summary>
public static class CloudAttributes
{
    public const FileAttributes Offline = FileAttributes.Offline;                 // 0x00001000
    public const FileAttributes RecallOnOpen = (FileAttributes)0x00040000;        // FILE_ATTRIBUTE_RECALL_ON_OPEN
    public const FileAttributes Pinned = (FileAttributes)0x00080000;              // FILE_ATTRIBUTE_PINNED
    public const FileAttributes Unpinned = (FileAttributes)0x00100000;            // FILE_ATTRIBUTE_UNPINNED
    public const FileAttributes RecallOnDataAccess = (FileAttributes)0x00400000;  // FILE_ATTRIBUTE_RECALL_ON_DATA_ACCESS

    /// <summary>
    /// True when reading the file's content would require downloading it from the cloud
    /// (the file is a dehydrated or partially hydrated placeholder).
    /// </summary>
    public static bool IsContentNotLocal(FileAttributes attributes) =>
        (attributes & (RecallOnDataAccess | RecallOnOpen | Offline)) != 0;

    /// <summary>
    /// Cloud placeholders are reparse points too. We must not treat them as links to skip.
    /// A placeholder carries at least one of the cloud bits.
    /// </summary>
    public static bool IsCloudPlaceholderReparse(FileAttributes attributes) =>
        (attributes & FileAttributes.ReparsePoint) != 0
        && (attributes & (RecallOnDataAccess | RecallOnOpen | Offline | Pinned | Unpinned)) != 0;

    /// <summary>Attributes worth carrying over to a copy (never the cloud/sync bits).</summary>
    public static FileAttributes CopyableAttributes(FileAttributes attributes) =>
        attributes & (FileAttributes.ReadOnly | FileAttributes.Hidden | FileAttributes.Archive);
}
