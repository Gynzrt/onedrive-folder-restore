using System.Text.Json;
using OneDriveFolderRestore.Core.Cloud;
using OneDriveFolderRestore.Core.Discovery;
using OneDriveFolderRestore.Core.Execution;
using OneDriveFolderRestore.Core.IO;
using OneDriveFolderRestore.Core.Planning;
using OneDriveFolderRestore.Core.Scanning;

namespace OneDriveFolderRestore.Tests.Integration;

/// <summary>End-to-end runs against the real NTFS file system in a temporary folder.</summary>
public sealed class PhysicalCopyTests : IDisposable
{
    private readonly TempDirectory temp = new();
    private readonly PhysicalFileSystem fs = new();
    private readonly string src;
    private readonly string dst;

    public PhysicalCopyTests()
    {
        src = temp.Combine("OneDrive", "Desktop");
        dst = temp.Combine("Desktop");
        Directory.CreateDirectory(src);
    }

    public void Dispose() => temp.Dispose();

    private (CopyPlan Plan, ExecutionResult Result) Run(PlanOptions? options = null, IJournal? journal = null)
    {
        var pair = new FolderPair(null, src, dst, FolderState.Manual, null, []);
        var scan = new FolderScanner(fs).Scan(pair);
        var plan = new CopyPlanner(fs).Plan([scan], options ?? new PlanOptions { ReserveBytes = 0 });
        var result = new CopyExecutor(fs, new CloudFilesApiDownloader(), journal ?? new NullJournal()).Execute(plan);
        return (plan, result);
    }

    [Fact]
    public void Copies_tree_with_vietnamese_names_and_verifies_content()
    {
        temp.Write(@"OneDrive\Desktop\Hồ sơ\Báo cáo tháng 12.txt", "Nội dung tiếng Việt có dấu");
        temp.Write(@"OneDrive\Desktop\ảnh\đường.bin", new string('z', 3 * 1024 * 1024 + 17));

        var (_, result) = Run();

        Assert.All(result.Outcomes, o => Assert.Equal(OutcomeKind.Copied, o.Kind));
        Assert.Equal("Nội dung tiếng Việt có dấu", File.ReadAllText(Path.Combine(dst, "Hồ sơ", "Báo cáo tháng 12.txt")));
        Assert.Equal(3 * 1024 * 1024 + 17, new FileInfo(Path.Combine(dst, "ảnh", "đường.bin")).Length);
        Assert.True(File.Exists(Path.Combine(src, "Hồ sơ", "Báo cáo tháng 12.txt")), "source must stay");
        Assert.Empty(Directory.EnumerateFiles(dst, "*" + PhysicalFileSystem.TemporarySuffix, SearchOption.AllDirectories));
    }

    [Fact]
    public void Existing_file_is_never_overwritten()
    {
        temp.Write(@"OneDrive\Desktop\note.txt", "from OneDrive");
        temp.Write(@"Desktop\note.txt", "my local edit");

        var (_, result) = Run();

        Assert.Equal(OutcomeKind.CopiedRenamed, Assert.Single(result.Outcomes).Kind);
        Assert.Equal("my local edit", File.ReadAllText(Path.Combine(dst, "note.txt")));
        Assert.Equal("from OneDrive", File.ReadAllText(Path.Combine(dst, "note (OneDrive).txt")));
    }

    [Fact]
    public void Second_run_finds_everything_already_present()
    {
        temp.Write(@"OneDrive\Desktop\a.txt", "alpha");
        temp.Write(@"OneDrive\Desktop\b\c.txt", "charlie");
        Run();

        var (_, second) = Run();

        Assert.All(second.Outcomes, o => Assert.Equal(OutcomeKind.AlreadyPresentIdentical, o.Kind));
        Assert.Equal(2, Directory.EnumerateFiles(dst, "*", SearchOption.AllDirectories).Count());
    }

    [Fact]
    public void Second_run_does_not_duplicate_renamed_copies()
    {
        temp.Write(@"OneDrive\Desktop\ghi chú.txt", "bản OneDrive");
        temp.Write(@"Desktop\ghi chú.txt", "bản trên máy");
        Run();

        var (_, second) = Run();

        Assert.Equal(OutcomeKind.AlreadyPresentIdentical, Assert.Single(second.Outcomes).Kind);
        Assert.Equal(2, Directory.GetFiles(dst).Length);
    }

    [Fact]
    public void Preserves_timestamps_and_read_only_attribute()
    {
        var file = temp.Write(@"OneDrive\Desktop\old.txt", "old");
        var written = new DateTime(2019, 3, 4, 5, 6, 7, DateTimeKind.Utc);
        File.SetLastWriteTimeUtc(file, written);
        File.SetAttributes(file, FileAttributes.ReadOnly);

        Run();

        var copy = new FileInfo(Path.Combine(dst, "old.txt"));
        Assert.Equal(written, copy.LastWriteTimeUtc);
        Assert.True(copy.IsReadOnly);
    }

    [Fact]
    public void Handles_paths_longer_than_260_characters()
    {
        var deep = string.Join('\\', Enumerable.Repeat("thu-muc-rat-dai-0123456789", 12));
        temp.Write($@"OneDrive\Desktop\{deep}\file.txt", "deep");

        var (_, result) = Run();

        var o = Assert.Single(result.Outcomes);
        Assert.Equal(OutcomeKind.Copied, o.Kind);
        Assert.True(o.WrittenPath!.Length > 260);
        Assert.Equal("deep", File.ReadAllText(o.WrittenPath));
    }

    [Fact]
    public void Scan_does_not_create_anything()
    {
        temp.Write(@"OneDrive\Desktop\a.txt", "a");
        var pair = new FolderPair(null, src, dst, FolderState.Manual, null, []);

        var scan = new FolderScanner(fs).Scan(pair);
        _ = new CopyPlanner(fs).Plan([scan], new PlanOptions());

        Assert.False(Directory.Exists(dst));
    }

    [Fact]
    public void Junctions_inside_the_source_are_not_followed()
    {
        var outside = temp.Combine("outside");
        temp.Write(@"outside\secret.txt", "must not be copied");
        var link = Path.Combine(src, "link");
        CreateDirectoryLink(link, outside);
        temp.Write(@"OneDrive\Desktop\real.txt", "real");

        var pair = new FolderPair(null, src, dst, FolderState.Manual, null, []);
        var scan = new FolderScanner(fs).Scan(pair);

        Assert.Single(scan.Files);
        Assert.Contains(scan.SkippedDirectories, d => d.Path == link);
    }

    /// <summary>Symbolic links need Developer Mode or admin; a junction (mklink /J) needs neither.</summary>
    private static void CreateDirectoryLink(string link, string target)
    {
        try
        {
            Directory.CreateSymbolicLink(link, target);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            using var p = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("cmd.exe", $"/c mklink /J \"{link}\" \"{target}\"")
            {
                UseShellExecute = false,
                CreateNoWindow = true,
            })!;
            p.WaitForExit();
            Assert.True(Directory.Exists(link), "could not create a junction for the test");
        }
    }

    [Fact]
    public void Journal_records_every_file_with_hashes()
    {
        temp.Write(@"OneDrive\Desktop\a.txt", "alpha");
        temp.Write(@"OneDrive\Desktop\desktop.ini", "[x]");
        var journalPath = temp.Combine("logs", "run.jsonl");

        using (var journal = new JsonLinesJournal(journalPath))
        {
            Run(journal: journal);
        }

        var lines = File.ReadAllLines(journalPath).Select(l => JsonDocument.Parse(l).RootElement).ToList();
        Assert.Equal("run-started", lines[0].GetProperty("event").GetString());
        Assert.Equal("run-finished", lines[^1].GetProperty("event").GetString());
        var copied = lines.Single(l => l.GetProperty("event").GetString() == "file" && l.GetProperty("outcome").GetString() == "Copied");
        Assert.Equal(64, copied.GetProperty("sourceSha256").GetString()!.Length);
        Assert.Equal(copied.GetProperty("sourceSha256").GetString(), copied.GetProperty("destinationSha256").GetString());
        Assert.Contains(lines, l => l.TryGetProperty("outcome", out var v) && v.GetString() == "SkippedIgnored");
    }

    [Fact]
    public void Physical_file_system_refuses_to_delete_non_temporary_files()
    {
        var file = temp.Write("keep.txt", "keep");
        Assert.Throws<InvalidOperationException>(() => fs.DeleteOwnTemporaryFile(file));
        Assert.True(File.Exists(file));
    }

    [Fact]
    public void Physical_create_new_refuses_existing_file()
    {
        var file = temp.Write("exists.txt", "keep");
        Assert.Throws<IOException>(() => fs.CreateNew(file));
        Assert.Equal("keep", File.ReadAllText(file));
    }
}
