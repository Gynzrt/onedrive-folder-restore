namespace OneDriveFolderRestore.Core.IO;

/// <summary><see cref="IFileSystem"/> backed by the real Windows file system.</summary>
public sealed class PhysicalFileSystem : IFileSystem
{
    public const string TemporarySuffix = ".ofr-partial";

    public bool DirectoryExists(string path) => Directory.Exists(path);

    public bool PathExists(string path) => File.Exists(path) || Directory.Exists(path);

    public FileEntry? TryGetFile(string path)
    {
        var info = new FileInfo(path);
        return info.Exists ? ToEntry(info) : null;
    }

    public IEnumerable<FileEntry> EnumerateFiles(string root, Action<string, string> onSkippedDirectory)
    {
        var pending = new Stack<DirectoryInfo>();
        pending.Push(new DirectoryInfo(root));
        var options = new EnumerationOptions
        {
            RecurseSubdirectories = false,
            IgnoreInaccessible = false,
            AttributesToSkip = 0,
            ReturnSpecialDirectories = false,
        };

        while (pending.Count > 0)
        {
            var dir = pending.Pop();
            FileSystemInfo[] children;
            try
            {
                children = dir.GetFileSystemInfos("*", options);
            }
            catch (Exception ex) when (ex is UnauthorizedAccessException or IOException)
            {
                onSkippedDirectory(dir.FullName, ex.Message);
                continue;
            }

            foreach (var child in children)
            {
                if (child is DirectoryInfo sub)
                {
                    if ((sub.Attributes & FileAttributes.ReparsePoint) != 0
                        && !CloudAttributes.IsCloudPlaceholderReparse(sub.Attributes))
                    {
                        onSkippedDirectory(sub.FullName, "link/junction (not followed)");
                        continue;
                    }

                    pending.Push(sub);
                }
                else if (child is FileInfo file)
                {
                    yield return ToEntry(file);
                }
            }
        }
    }

    public Stream OpenRead(string path) =>
        new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 1 << 16, FileOptions.SequentialScan);

    public Stream CreateNew(string path) =>
        new FileStream(path, FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None, 1 << 16, FileOptions.SequentialScan);

    public void CreateDirectory(string path) => Directory.CreateDirectory(path);

    public void MoveNoOverwrite(string sourcePath, string destinationPath) =>
        File.Move(sourcePath, destinationPath, overwrite: false);

    public void DeleteOwnTemporaryFile(string path)
    {
        if (!path.EndsWith(TemporarySuffix, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException($"Refusing to delete a file that is not a temporary copy: {path}");
        }

        File.Delete(path);
    }

    public void SetTimes(string path, DateTime creationTimeUtc, DateTime lastWriteTimeUtc)
    {
        File.SetCreationTimeUtc(path, creationTimeUtc);
        File.SetLastWriteTimeUtc(path, lastWriteTimeUtc);
    }

    public void SetAttributes(string path, FileAttributes attributes) => File.SetAttributes(path, attributes);

    public long GetAvailableFreeSpace(string path)
    {
        var root = Path.GetPathRoot(Path.GetFullPath(path))
            ?? throw new ArgumentException($"Path has no root: {path}", nameof(path));
        return new DriveInfo(root).AvailableFreeSpace;
    }

    private static FileEntry ToEntry(FileInfo info) =>
        new(info.FullName, info.Length, info.Attributes, info.CreationTimeUtc, info.LastWriteTimeUtc);
}
