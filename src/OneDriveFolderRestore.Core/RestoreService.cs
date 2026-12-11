using OneDriveFolderRestore.Core.Cloud;
using OneDriveFolderRestore.Core.Discovery;
using OneDriveFolderRestore.Core.Environment;
using OneDriveFolderRestore.Core.Execution;
using OneDriveFolderRestore.Core.IO;
using OneDriveFolderRestore.Core.Planning;
using OneDriveFolderRestore.Core.Scanning;

namespace OneDriveFolderRestore.Core;

/// <summary>The three steps shared by the command line and the desktop app: scan, plan, copy.</summary>
public sealed class RestoreService(
    IShellEnvironment shell,
    IOneDriveConfigurationReader configurationReader,
    IFileSystem fileSystem,
    ICloudFileDownloader downloader)
{
    public static RestoreService CreateDefault() => new(
        new WindowsShellEnvironment(),
        new RegistryOneDriveConfigurationReader(),
        new PhysicalFileSystem(),
        new CloudFilesApiDownloader());

    public DiscoveryResult Discover() => new FolderDiscovery(shell, configurationReader, fileSystem).Discover();

    public FolderPair CreateManualPair(string source, string destination) =>
        new FolderDiscovery(shell, configurationReader, fileSystem).CreateManual(source, destination);

    /// <summary>Read-only scan of the supported folders. Unsupported folders are not even listed.</summary>
    public IReadOnlyList<FolderScan> Scan(IEnumerable<FolderPair> folders, CancellationToken cancellationToken = default)
    {
        var scanner = new FolderScanner(fileSystem);
        return folders.Where(f => f.IsSupported).Select(f => scanner.Scan(f, cancellationToken)).ToList();
    }

    public CopyPlan Plan(IReadOnlyList<FolderScan> scans, PlanOptions options) =>
        new CopyPlanner(fileSystem).Plan(scans, options);

    public ExecutionResult Execute(CopyPlan plan, IJournal journal, IProgress<CopyProgress>? progress = null, CancellationToken cancellationToken = default) =>
        new CopyExecutor(fileSystem, downloader, journal).Execute(plan, progress, cancellationToken);
}
