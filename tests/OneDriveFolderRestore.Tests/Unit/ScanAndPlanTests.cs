using OneDriveFolderRestore.Core.Discovery;
using OneDriveFolderRestore.Core.IO;
using OneDriveFolderRestore.Core.Planning;
using OneDriveFolderRestore.Core.Scanning;
using OneDriveFolderRestore.Tests.Fakes;

namespace OneDriveFolderRestore.Tests.Unit;

public class ScanAndPlanTests
{
    internal const string Src = @"C:\Users\an\OneDrive\Desktop";
    internal const string Dst = @"C:\Users\an\Desktop";
    internal const FileAttributes CloudOnly = FileAttributes.Archive | FileAttributes.ReparsePoint
        | CloudAttributes.RecallOnDataAccess | FileAttributes.Offline | CloudAttributes.Unpinned;

    private readonly FakeFileSystem fs = new();

    internal static FolderPair Pair(string src = Src, string dst = Dst, params Finding[] findings) =>
        new(null, src, dst, FolderState.Manual, null, findings);

    [Fact]
    public void Scan_reads_metadata_only_and_never_content()
    {
        fs.AddFile(Src + @"\a.txt", "hello");
        fs.AddFile(Src + @"\cloud.docx", "remote", CloudOnly);

        var scan = new FolderScanner(fs).Scan(Pair());

        Assert.Equal(2, scan.FileCount);
        Assert.Equal(1, scan.CloudOnlyCount);
        Assert.Equal(6, scan.CloudOnlyBytes);
        Assert.Empty(fs.Reads);
        Assert.DoesNotContain(fs.Files.Keys, k => k.StartsWith(Dst, StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void Scan_classifies_destination_state()
    {
        fs.AddFile(Src + @"\same.txt", "12345");
        fs.AddFile(Dst + @"\same.txt", "abcde");
        fs.AddFile(Src + @"\diff.txt", "123");
        fs.AddFile(Dst + @"\diff.txt", "longer text");
        fs.AddFile(Src + @"\new.txt", "x");
        fs.AddFile(Src + @"\folder", "file named like a folder");
        fs.AddDirectory(Dst + @"\folder");

        var scan = new FolderScanner(fs).Scan(Pair());
        DestinationStatus Of(string n) => scan.Files.Single(f => f.RelativePath == n).Destination;

        Assert.Equal(DestinationStatus.ExistsSameSize, Of("same.txt"));
        Assert.Equal(DestinationStatus.ExistsDifferentSize, Of("diff.txt"));
        Assert.Equal(DestinationStatus.Missing, Of("new.txt"));
        Assert.Equal(DestinationStatus.ExistsAsDirectory, Of("folder"));
    }

    [Theory]
    [InlineData("desktop.ini", IgnoreReason.SystemFile)]
    [InlineData("Thumbs.db", IgnoreReason.SystemFile)]
    [InlineData("~$report.docx", IgnoreReason.OfficeLockFile)]
    [InlineData("x.txt.ofr-partial", IgnoreReason.ToolTemporaryFile)]
    [InlineData("report.docx", IgnoreReason.None)]
    public void Ignore_rules(string name, IgnoreReason expected)
    {
        var entry = new FileEntry(@"C:\x\" + name, 1, FileAttributes.Normal, DateTime.UtcNow, DateTime.UtcNow);
        Assert.Equal(expected, FolderScanner.Classify(entry));
    }

    [Fact]
    public void Skipped_link_directories_are_reported()
    {
        fs.AddFile(Src + @"\link\inside.txt", "x");
        fs.SkippedDirectories[Src + @"\link"] = "link/junction (not followed)";

        var scan = new FolderScanner(fs).Scan(Pair());

        Assert.Equal(0, scan.FileCount);
        Assert.Single(scan.SkippedDirectories);
    }

    [Fact]
    public void Plan_keeps_both_files_on_conflict_by_default()
    {
        fs.AddFile(Src + @"\report.docx", "new version");
        fs.AddFile(Dst + @"\report.docx", "old");
        fs.AddFile(Dst + @"\report (OneDrive).docx", "older rename");

        var plan = PlanFor(new PlanOptions());

        var item = Assert.Single(plan.Items);
        Assert.Equal(PlannedAction.CopyRenamed, item.Action);
        Assert.Equal(Dst + @"\report (OneDrive 2).docx", item.TargetPath);
        Assert.False(item.CompareBeforeCopy);
    }

    [Fact]
    public void Plan_skip_policy_leaves_conflicts_alone()
    {
        fs.AddFile(Src + @"\report.docx", "new version");
        fs.AddFile(Dst + @"\report.docx", "old");

        var item = Assert.Single(PlanFor(new PlanOptions { Conflicts = ConflictPolicy.Skip }).Items);

        Assert.Equal(PlannedAction.SkipConflict, item.Action);
    }

    [Fact]
    public void Same_size_conflict_is_compared_before_copy()
    {
        fs.AddFile(Src + @"\a.txt", "abc");
        fs.AddFile(Dst + @"\a.txt", "xyz");

        var item = Assert.Single(PlanFor(new PlanOptions()).Items);

        Assert.True(item.CompareBeforeCopy);
        Assert.Equal(PlannedAction.CopyRenamed, item.Action);
    }

    [Fact]
    public void Cloud_only_files_are_skipped_unless_download_is_allowed()
    {
        fs.AddFile(Src + @"\cloud.pdf", "remote data", CloudOnly);

        var skipped = Assert.Single(PlanFor(new PlanOptions { DownloadCloudOnlyFiles = false }).Items);
        var download = Assert.Single(PlanFor(new PlanOptions { DownloadCloudOnlyFiles = true }).Items);

        Assert.Equal(PlannedAction.SkipCloudOnly, skipped.Action);
        Assert.Equal(PlannedAction.Copy, download.Action);
        Assert.True(download.NeedsDownload);
    }

    [Fact]
    public void Free_space_check_counts_downloads_twice_and_blocks_when_short()
    {
        fs.AddFile(Src + @"\cloud.bin", new string('x', 1000), CloudOnly);
        fs.FreeSpace = 1500;

        var plan = PlanFor(new PlanOptions { DownloadCloudOnlyFiles = true, ReserveBytes = 0 });

        Assert.Equal(2000, Assert.Single(plan.Drives).RequiredBytes);
        Assert.False(plan.CanExecute);
        Assert.Contains(plan.Blockers, b => b.Blocker == PlanBlocker.NotEnoughFreeSpace);
    }

    [Fact]
    public void Unsupported_folder_blocks_the_plan()
    {
        fs.AddFile(Src + @"\a.txt", "a");
        var pair = Pair(findings: new Finding(FindingCode.BusinessAccountNotSupported));
        var scan = new FolderScanner(fs).Scan(pair);

        var plan = new CopyPlanner(fs).Plan([scan], new PlanOptions());

        Assert.False(plan.CanExecute);
        Assert.Empty(plan.Items);
    }

    [Fact]
    public void Renamed_targets_never_collide_with_each_other()
    {
        // Source has both "a.txt" and "a (OneDrive).txt"; destination already has "a.txt".
        fs.AddFile(Src + @"\a.txt", "one");
        fs.AddFile(Src + @"\a (OneDrive).txt", "two");
        fs.AddFile(Dst + @"\a.txt", "existing!");

        var plan = PlanFor(new PlanOptions());
        var targets = plan.Items.Select(i => i.TargetPath).ToList();

        Assert.Equal(targets.Count, targets.Distinct(StringComparer.OrdinalIgnoreCase).Count());
    }

    [Theory]
    [InlineData(@"C:\d\report.docx", @"C:\d\report (OneDrive).docx")]
    [InlineData(@"C:\d\archive.tar.gz", @"C:\d\archive.tar (OneDrive).gz")]
    [InlineData(@"C:\d\README", @"C:\d\README (OneDrive)")]
    [InlineData(@"C:\d\.gitconfig", @"C:\d\.gitconfig (OneDrive)")]
    public void Conflict_names(string path, string expected) =>
        Assert.Equal(expected, ConflictNaming.NextFreeName(path, "OneDrive", _ => false));

    private CopyPlan PlanFor(PlanOptions options)
    {
        var scan = new FolderScanner(fs).Scan(Pair());
        return new CopyPlanner(fs).Plan([scan], options);
    }
}
