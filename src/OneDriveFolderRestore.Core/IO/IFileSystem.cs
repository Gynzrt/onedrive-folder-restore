namespace OneDriveFolderRestore.Core.IO;

/// <summary>
/// The only file operations the tool is allowed to perform. Notice what is missing on purpose:
/// there is no "overwrite" and no way to delete a file that the tool did not create itself.
/// </summary>
public interface IFileSystem
{
    bool DirectoryExists(string path);

    FileEntry? TryGetFile(string path);

    bool PathExists(string path);

    /// <summary>
    /// Lists files below <paramref name="root"/> using metadata only (never reads content,
    /// so cloud-only files are not downloaded). Directory links/junctions are not followed;
    /// they are reported through <paramref name="onSkippedDirectory"/>.
    /// </summary>
    IEnumerable<FileEntry> EnumerateFiles(
        string root,
        Action<string, string> onSkippedDirectory);

    Stream OpenRead(string path);

    /// <summary>Creates a new file. Fails if anything already exists at <paramref name="path"/>.</summary>
    Stream CreateNew(string path);

    void CreateDirectory(string path);

    /// <summary>Renames a file. Fails if the destination already exists (never overwrites).</summary>
    void MoveNoOverwrite(string sourcePath, string destinationPath);

    /// <summary>Deletes a temporary file that this tool created during the current copy.</summary>
    void DeleteOwnTemporaryFile(string path);

    void SetTimes(string path, DateTime creationTimeUtc, DateTime lastWriteTimeUtc);

    void SetAttributes(string path, FileAttributes attributes);

    long GetAvailableFreeSpace(string path);
}
