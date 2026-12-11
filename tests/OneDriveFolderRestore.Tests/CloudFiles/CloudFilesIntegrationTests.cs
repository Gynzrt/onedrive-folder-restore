using System.Security.Cryptography;
using OneDriveFolderRestore.Core.Cloud;
using OneDriveFolderRestore.Core.Discovery;
using OneDriveFolderRestore.Core.Execution;
using OneDriveFolderRestore.Core.IO;
using OneDriveFolderRestore.Core.Planning;
using OneDriveFolderRestore.Core.Scanning;
using OneDriveFolderRestore.Tests.Integration;

namespace OneDriveFolderRestore.Tests.CloudFiles;

/// <summary>
/// Uses genuine cloud placeholders created through the Windows Cloud Files API (see
/// <see cref="TestSyncProvider"/>). This exercises the real attribute bits and the real
/// CfHydratePlaceholder download path, without any OneDrive account.
/// </summary>
[Collection("CloudFiles")]
public sealed class CloudFilesIntegrationTests : IDisposable
{
    private readonly TempDirectory temp = new();
    private readonly TestSyncProvider provider;
    private readonly PhysicalFileSystem fs = new();
    private readonly string dst;

    public CloudFilesIntegrationTests()
    {
        provider = TestSyncProvider.TryCreate(temp.Combine("CloudRoot"), out var reason)
            ?? throw new InvalidOperationException("Cloud Files API unavailable on this machine: " + reason);
        dst = temp.Combine("Desktop");
    }

    public void Dispose()
    {
        provider.Dispose();
        temp.Dispose();
    }

    private static byte[] RandomBytes(int length)
    {
        var data = new byte[length];
        new Random(length).NextBytes(data);
        return data;
    }

    private (CopyPlan Plan, ExecutionResult Result) Run(bool download)
    {
        var pair = new FolderPair(null, provider.Root, dst, FolderState.Manual, null, []);
        var scan = new FolderScanner(fs).Scan(pair);
        var plan = new CopyPlanner(fs).Plan([scan], new PlanOptions { DownloadCloudOnlyFiles = download, ReserveBytes = 0 });
        return (plan, new CopyExecutor(fs, new CloudFilesApiDownloader(), new NullJournal()).Execute(plan));
    }

    [Fact]
    public void Placeholder_is_detected_as_cloud_only_without_downloading_it()
    {
        var path = provider.AddPlaceholder("report.docx", RandomBytes(100_000), DateTime.UtcNow);
        var before = TestSyncProvider.FetchCount;

        var entry = fs.TryGetFile(path)!;
        var pair = new FolderPair(null, provider.Root, dst, FolderState.Manual, null, []);
        var scan = new FolderScanner(fs).Scan(pair);
        _ = new CopyPlanner(fs).Plan([scan], new PlanOptions { DownloadCloudOnlyFiles = true });

        Assert.True(entry.IsCloudOnly, $"attributes: {entry.Attributes}");
        Assert.False(entry.IsReparsePoint, "a placeholder must not be mistaken for a link");
        Assert.Equal(1, scan.CloudOnlyCount);
        Assert.Equal(100_000, scan.CloudOnlyBytes);
        Assert.Equal(before, TestSyncProvider.FetchCount);
        Assert.True(fs.TryGetFile(path)!.IsCloudOnly, "scan and plan must not hydrate");
    }

    [Fact]
    public void Download_then_copy_produces_identical_content()
    {
        var content = RandomBytes(5 * 1024 * 1024 + 123);
        var lastWrite = new DateTime(2024, 2, 3, 4, 5, 6, DateTimeKind.Utc);
        provider.AddPlaceholder("Ảnh chuyến đi.jpg", content, lastWrite);

        var (_, result) = Run(download: true);

        var o = Assert.Single(result.Outcomes);
        Assert.Equal(OutcomeKind.Copied, o.Kind);
        Assert.True(o.Downloaded);
        Assert.Equal(Convert.ToHexString(SHA256.HashData(content)), o.SourceSha256);
        Assert.Equal(o.SourceSha256, o.DestinationSha256);
        Assert.Equal(content, File.ReadAllBytes(Path.Combine(dst, "Ảnh chuyến đi.jpg")));
        Assert.Equal(lastWrite, File.GetLastWriteTimeUtc(Path.Combine(dst, "Ảnh chuyến đi.jpg")));
        Assert.False(CloudAttributes.IsContentNotLocal(File.GetAttributes(Path.Combine(dst, "Ảnh chuyến đi.jpg"))));
    }

    [Fact]
    public void Cloud_only_file_is_left_alone_when_download_is_not_allowed()
    {
        var path = provider.AddPlaceholder("big.zip", RandomBytes(10_000), DateTime.UtcNow);
        var before = TestSyncProvider.FetchCount;

        var (_, result) = Run(download: false);

        Assert.Equal(OutcomeKind.SkippedCloudOnly, Assert.Single(result.Outcomes).Kind);
        Assert.Equal(before, TestSyncProvider.FetchCount);
        Assert.True(fs.TryGetFile(path)!.IsCloudOnly);
        Assert.False(Directory.Exists(dst) && Directory.EnumerateFiles(dst).Any());
    }

    [Fact]
    public void Download_failure_when_sync_client_is_not_running_is_reported()
    {
        provider.AddPlaceholder("offline.txt", RandomBytes(4096), DateTime.UtcNow);
        provider.Disconnect();

        var (_, result) = Run(download: true);

        var o = Assert.Single(result.Outcomes);
        Assert.Equal(OutcomeKind.Failed, o.Kind);
        Assert.Equal(FailureReason.DownloadFailed, o.Failure);
        Assert.False(File.Exists(Path.Combine(dst, "offline.txt")));
    }
}

[CollectionDefinition("CloudFiles", DisableParallelization = true)]
public sealed class CloudFilesTestGroup;
