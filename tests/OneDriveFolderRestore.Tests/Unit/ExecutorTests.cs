using System.Security.Cryptography;
using System.Text;
using OneDriveFolderRestore.Core.Execution;
using OneDriveFolderRestore.Core.IO;
using OneDriveFolderRestore.Core.Planning;
using OneDriveFolderRestore.Core.Scanning;
using OneDriveFolderRestore.Tests.Fakes;
using static OneDriveFolderRestore.Tests.Unit.ScanAndPlanTests;

namespace OneDriveFolderRestore.Tests.Unit;

public class ExecutorTests
{
    private readonly FakeFileSystem fs = new();
    private readonly FakeDownloader downloader;

    public ExecutorTests() => downloader = new FakeDownloader(fs);

    private static string Sha(string text) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text)));

    private ExecutionResult Run(PlanOptions? options = null)
    {
        var scan = new FolderScanner(fs).Scan(Pair());
        var plan = new CopyPlanner(fs).Plan([scan], options ?? new PlanOptions());
        return new CopyExecutor(fs, downloader, new NullJournal()).Execute(plan);
    }

    [Fact]
    public void Copies_with_matching_hashes_and_preserves_source_and_times()
    {
        var lastWrite = new DateTime(2025, 5, 6, 7, 8, 9, DateTimeKind.Utc);
        fs.AddFile(Src + @"\sub\a.txt", "hello world", FileAttributes.Archive | FileAttributes.ReadOnly, lastWrite);

        var result = Run();

        var o = Assert.Single(result.Outcomes);
        Assert.Equal(OutcomeKind.Copied, o.Kind);
        Assert.Equal(Sha("hello world"), o.SourceSha256);
        Assert.Equal(o.SourceSha256, o.DestinationSha256);
        Assert.Equal("hello world", fs.ReadText(Dst + @"\sub\a.txt"));
        Assert.Equal("hello world", fs.ReadText(Src + @"\sub\a.txt"));
        Assert.Equal(lastWrite, fs.Files[Dst + @"\sub\a.txt"].LastWrite);
        Assert.True(fs.Files[Dst + @"\sub\a.txt"].Attributes.HasFlag(FileAttributes.ReadOnly));
        Assert.DoesNotContain(fs.Files.Keys, k => k.EndsWith(PhysicalFileSystem.TemporarySuffix, StringComparison.Ordinal));
    }

    [Fact]
    public void Never_overwrites_existing_file_and_keeps_both()
    {
        fs.AddFile(Src + @"\r.txt", "from onedrive");
        fs.AddFile(Dst + @"\r.txt", "local");

        var o = Assert.Single(Run().Outcomes);

        Assert.Equal(OutcomeKind.CopiedRenamed, o.Kind);
        Assert.Equal("local", fs.ReadText(Dst + @"\r.txt"));
        Assert.Equal("from onedrive", fs.ReadText(Dst + @"\r (OneDrive).txt"));
    }

    [Fact]
    public void Identical_existing_file_is_not_copied_again()
    {
        fs.AddFile(Src + @"\same.txt", "same content");
        fs.AddFile(Dst + @"\same.txt", "same content");

        var o = Assert.Single(Run().Outcomes);

        Assert.Equal(OutcomeKind.AlreadyPresentIdentical, o.Kind);
        Assert.False(fs.Files.ContainsKey(Dst + @"\same (OneDrive).txt"));
    }

    [Fact]
    public void Same_size_but_different_content_is_kept_as_both()
    {
        fs.AddFile(Src + @"\s.txt", "aaaa");
        fs.AddFile(Dst + @"\s.txt", "bbbb");

        var o = Assert.Single(Run().Outcomes);

        Assert.Equal(OutcomeKind.CopiedRenamed, o.Kind);
        Assert.Equal("bbbb", fs.ReadText(Dst + @"\s.txt"));
        Assert.Equal("aaaa", fs.ReadText(Dst + @"\s (OneDrive).txt"));
    }

    [Fact]
    public void Never_deletes_a_temporary_name_that_another_program_created()
    {
        fs.AddFile(Src + @"\a.txt", "data");
        var foreign = Dst + @"\a.txt.ofr-partial";
        fs.BeforeOpenRead = path =>
        {
            if (path == Src + @"\a.txt" && !fs.Files.ContainsKey(foreign))
            {
                fs.AddFile(foreign, "not ours"); // appears between the name check and CreateNew
            }
        };

        var o = Assert.Single(Run().Outcomes);

        Assert.Equal(OutcomeKind.Failed, o.Kind);
        Assert.Equal("not ours", fs.ReadText(foreign));
        Assert.Empty(fs.Deleted);
    }

    [Fact]
    public void Rerun_recognises_a_copy_made_earlier_under_a_new_name()
    {
        fs.AddFile(Src + @"\r.txt", "from onedrive");
        fs.AddFile(Dst + @"\r.txt", "local");
        fs.AddFile(Dst + @"\r (OneDrive).txt", "something else!");
        fs.AddFile(Dst + @"\r (OneDrive 3).txt", "from onedrive");

        var o = Assert.Single(Run().Outcomes);

        Assert.Equal(OutcomeKind.AlreadyPresentIdentical, o.Kind);
        Assert.Equal(Dst + @"\r (OneDrive 3).txt", o.WrittenPath);
        Assert.False(fs.Files.ContainsKey(Dst + @"\r (OneDrive 2).txt"));
    }

    [Fact]
    public void Skip_policy_leaves_destination_untouched()
    {
        fs.AddFile(Src + @"\r.txt", "from onedrive");
        fs.AddFile(Dst + @"\r.txt", "local");

        var o = Assert.Single(Run(new PlanOptions { Conflicts = ConflictPolicy.Skip }).Outcomes);

        Assert.Equal(OutcomeKind.SkippedConflict, o.Kind);
        Assert.Equal("local", fs.ReadText(Dst + @"\r.txt"));
        Assert.Equal(2, fs.Files.Count);
    }

    [Fact]
    public void Cloud_only_file_is_downloaded_before_copy()
    {
        fs.AddFile(Src + @"\cloud.txt", "cloud content", CloudOnly);

        var o = Assert.Single(Run(new PlanOptions { DownloadCloudOnlyFiles = true }).Outcomes);

        Assert.Equal(OutcomeKind.Copied, o.Kind);
        Assert.True(o.Downloaded);
        Assert.Equal([Src + @"\cloud.txt"], downloader.Downloaded);
        Assert.Equal("cloud content", fs.ReadText(Dst + @"\cloud.txt"));
    }

    [Fact]
    public void Cloud_only_file_is_never_read_when_download_is_not_allowed()
    {
        fs.AddFile(Src + @"\cloud.txt", "cloud content", CloudOnly);

        var o = Assert.Single(Run().Outcomes);

        Assert.Equal(OutcomeKind.SkippedCloudOnly, o.Kind);
        Assert.Empty(downloader.Downloaded);
        Assert.Empty(fs.Reads);
    }

    [Fact]
    public void Failed_download_is_reported_and_nothing_is_written()
    {
        fs.AddFile(Src + @"\cloud.txt", "cloud content", CloudOnly);
        downloader.FailFor.Add(Src + @"\cloud.txt");

        var o = Assert.Single(Run(new PlanOptions { DownloadCloudOnlyFiles = true }).Outcomes);

        Assert.Equal(OutcomeKind.Failed, o.Kind);
        Assert.Equal(FailureReason.DownloadFailed, o.Failure);
        Assert.False(fs.Files.ContainsKey(Dst + @"\cloud.txt"));
    }

    [Fact]
    public void File_still_cloud_only_after_download_is_not_read()
    {
        fs.AddFile(Src + @"\cloud.txt", "cloud content", CloudOnly);
        downloader.LeaveCloudOnly.Add(Src + @"\cloud.txt");

        var o = Assert.Single(Run(new PlanOptions { DownloadCloudOnlyFiles = true }).Outcomes);

        Assert.Equal(FailureReason.StillCloudOnlyAfterDownload, o.Failure);
        Assert.Empty(fs.Reads);
    }

    [Fact]
    public void Source_changing_during_copy_fails_and_removes_partial_file()
    {
        fs.AddFile(Src + @"\busy.txt", "version 1");
        fs.AfterRead = path =>
        {
            if (path.StartsWith(Src, StringComparison.OrdinalIgnoreCase))
            {
                fs.Files[path].LastWrite = DateTime.UtcNow;
            }
        };

        var o = Assert.Single(Run().Outcomes);

        Assert.Equal(FailureReason.SourceChangedDuringCopy, o.Failure);
        Assert.False(fs.Files.ContainsKey(Dst + @"\busy.txt"));
        Assert.Single(fs.Deleted);
        Assert.EndsWith(PhysicalFileSystem.TemporarySuffix, fs.Deleted[0], StringComparison.Ordinal);
    }

    [Fact]
    public void Target_taken_by_another_program_at_the_last_moment_gets_a_new_name()
    {
        fs.AddFile(Src + @"\race.txt", "ours");
        fs.BeforeMove = target =>
        {
            if (target == Dst + @"\race.txt" && !fs.Files.ContainsKey(target))
            {
                fs.AddFile(target, "someone else's");
            }
        };

        var o = Assert.Single(Run().Outcomes);

        Assert.Equal(OutcomeKind.CopiedRenamed, o.Kind);
        Assert.Equal("someone else's", fs.ReadText(Dst + @"\race.txt"));
        Assert.Equal("ours", fs.ReadText(Dst + @"\race (OneDrive).txt"));
    }

    [Fact]
    public void Missing_source_is_reported()
    {
        fs.AddFile(Src + @"\gone.txt", "x");
        var scan = new FolderScanner(fs).Scan(Pair());
        var plan = new CopyPlanner(fs).Plan([scan], new PlanOptions());
        fs.Files.Remove(Src + @"\gone.txt");

        var o = Assert.Single(new CopyExecutor(fs, downloader, new NullJournal()).Execute(plan).Outcomes);

        Assert.Equal(FailureReason.SourceMissing, o.Failure);
    }

    [Fact]
    public void Plan_with_blockers_is_refused()
    {
        fs.AddFile(Src + @"\big.bin", "data");
        fs.FreeSpace = 0;
        var scan = new FolderScanner(fs).Scan(Pair());
        var plan = new CopyPlanner(fs).Plan([scan], new PlanOptions());

        Assert.Throws<InvalidOperationException>(() => new CopyExecutor(fs, downloader, new NullJournal()).Execute(plan));
        Assert.False(fs.Files.ContainsKey(Dst + @"\big.bin"));
    }

    [Fact]
    public void Cancellation_stops_before_next_file()
    {
        fs.AddFile(Src + @"\1.txt", "1");
        fs.AddFile(Src + @"\2.txt", "2");
        using var cts = new CancellationTokenSource();
        var scan = new FolderScanner(fs).Scan(Pair());
        var plan = new CopyPlanner(fs).Plan([scan], new PlanOptions());
        var progress = new SyncProgress(p =>
        {
            if (p.Done == 1)
            {
                cts.Cancel();
            }
        });

        var result = new CopyExecutor(fs, downloader, new NullJournal()).Execute(plan, progress, cts.Token);

        Assert.True(result.Cancelled);
        Assert.Single(result.Outcomes);
    }

    [Fact]
    public void Ignored_files_are_not_copied()
    {
        fs.AddFile(Src + @"\desktop.ini", "[.ShellClassInfo]");

        var o = Assert.Single(Run().Outcomes);

        Assert.Equal(OutcomeKind.SkippedIgnored, o.Kind);
        Assert.False(fs.Files.ContainsKey(Dst + @"\desktop.ini"));
    }

    private sealed class SyncProgress(Action<CopyProgress> onReport) : IProgress<CopyProgress>
    {
        public void Report(CopyProgress value) => onReport(value);
    }
}
