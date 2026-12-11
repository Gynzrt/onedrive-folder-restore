using System.Text;
using OneDriveFolderRestore.Core.IO;

namespace OneDriveFolderRestore.Tests.Fakes;

/// <summary>
/// In-memory file system. Reading a cloud-only file throws, so any test that accidentally reads
/// content during a scan or a skipped copy fails loudly.
/// </summary>
internal sealed class FakeFileSystem : IFileSystem
{
    private static readonly DateTime DefaultTime = new(2026, 1, 2, 3, 4, 5, DateTimeKind.Utc);

    public Dictionary<string, FakeFile> Files { get; } = new(StringComparer.OrdinalIgnoreCase);

    public HashSet<string> Directories { get; } = new(StringComparer.OrdinalIgnoreCase);

    public Dictionary<string, string> SkippedDirectories { get; } = new(StringComparer.OrdinalIgnoreCase);

    public long FreeSpace { get; set; } = 100L * 1024 * 1024 * 1024;

    public List<string> Reads { get; } = [];

    public List<string> Deleted { get; } = [];

    /// <summary>Called after a file has been fully read through <see cref="OpenRead"/>.</summary>
    public Action<string>? AfterRead { get; set; }

    /// <summary>Called when a file is opened for reading, before anything is returned.</summary>
    public Action<string>? BeforeOpenRead { get; set; }

    /// <summary>Called right before a rename, to simulate another program creating the target.</summary>
    public Action<string>? BeforeMove { get; set; }

    public FakeFile AddFile(string path, string content, FileAttributes attributes = FileAttributes.Archive, DateTime? lastWrite = null)
    {
        var file = new FakeFile(Encoding.UTF8.GetBytes(content), attributes, DefaultTime, lastWrite ?? DefaultTime);
        Files[path] = file;
        AddDirectory(Path.GetDirectoryName(path)!);
        return file;
    }

    public void AddDirectory(string path)
    {
        var current = path;
        while (!string.IsNullOrEmpty(current))
        {
            Directories.Add(Path.TrimEndingDirectorySeparator(current));
            current = Path.GetDirectoryName(current);
        }
    }

    public string ReadText(string path) => Encoding.UTF8.GetString(Files[path].Content);

    public bool DirectoryExists(string path) => Directories.Contains(Path.TrimEndingDirectorySeparator(path));

    public bool PathExists(string path) => Files.ContainsKey(path) || DirectoryExists(path);

    public FileEntry? TryGetFile(string path) =>
        Files.TryGetValue(path, out var f)
            ? new FileEntry(path, f.Content.Length, f.Attributes, f.Created, f.LastWrite)
            : null;

    public IEnumerable<FileEntry> EnumerateFiles(string root, Action<string, string> onSkippedDirectory)
    {
        var prefix = Path.TrimEndingDirectorySeparator(root) + "\\";
        foreach (var (dir, reason) in SkippedDirectories.Where(d => d.Key.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)))
        {
            onSkippedDirectory(dir, reason);
        }

        return Files.Keys
            .Where(p => p.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            .Where(p => !SkippedDirectories.Keys.Any(d => p.StartsWith(d + "\\", StringComparison.OrdinalIgnoreCase)))
            .Select(p => TryGetFile(p)!)
            .ToList();
    }

    public Stream OpenRead(string path)
    {
        BeforeOpenRead?.Invoke(path);
        var file = Files[path];
        if (CloudAttributes.IsContentNotLocal(file.Attributes))
        {
            throw new InvalidOperationException($"Test bug: content of cloud-only file read: {path}");
        }

        Reads.Add(path);
        return new NotifyingStream(file.Content, () => AfterRead?.Invoke(path));
    }

    public Stream CreateNew(string path)
    {
        if (PathExists(path))
        {
            throw new IOException($"Exists: {path}");
        }

        if (!DirectoryExists(Path.GetDirectoryName(path)!))
        {
            throw new DirectoryNotFoundException(path);
        }

        var file = new FakeFile([], FileAttributes.Archive, DateTime.UtcNow, DateTime.UtcNow);
        Files[path] = file;
        return new CapturingStream(bytes => file.Content = bytes);
    }

    public void CreateDirectory(string path) => AddDirectory(path);

    public void MoveNoOverwrite(string sourcePath, string destinationPath)
    {
        BeforeMove?.Invoke(destinationPath);
        if (PathExists(destinationPath))
        {
            throw new IOException($"Exists: {destinationPath}");
        }

        Files[destinationPath] = Files[sourcePath];
        Files.Remove(sourcePath);
    }

    public void DeleteOwnTemporaryFile(string path)
    {
        if (!path.EndsWith(PhysicalFileSystem.TemporarySuffix, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException($"Refusing to delete non-temporary file: {path}");
        }

        Deleted.Add(path);
        Files.Remove(path);
    }

    public void SetTimes(string path, DateTime creationTimeUtc, DateTime lastWriteTimeUtc)
    {
        Files[path].Created = creationTimeUtc;
        Files[path].LastWrite = lastWriteTimeUtc;
    }

    public void SetAttributes(string path, FileAttributes attributes) => Files[path].Attributes = attributes;

    public long GetAvailableFreeSpace(string path) => FreeSpace;

    private sealed class NotifyingStream(byte[] data, Action onEnd) : MemoryStream(data, writable: false)
    {
        private bool notified;

        public override int Read(byte[] buffer, int offset, int count)
        {
            var n = base.Read(buffer, offset, count);
            if (n == 0 && !notified)
            {
                notified = true;
                onEnd();
            }

            return n;
        }
    }

    private sealed class CapturingStream(Action<byte[]> onWrite) : MemoryStream
    {
        public override void Flush()
        {
            base.Flush();
            onWrite(ToArray());
        }

        protected override void Dispose(bool disposing)
        {
            onWrite(ToArray());
            base.Dispose(disposing);
        }
    }
}

internal sealed class FakeFile(byte[] content, FileAttributes attributes, DateTime created, DateTime lastWrite)
{
    public byte[] Content { get; set; } = content;

    public FileAttributes Attributes { get; set; } = attributes;

    public DateTime Created { get; set; } = created;

    public DateTime LastWrite { get; set; } = lastWrite;
}
