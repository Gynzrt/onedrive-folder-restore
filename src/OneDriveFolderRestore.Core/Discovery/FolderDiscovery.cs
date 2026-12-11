using OneDriveFolderRestore.Core.Environment;
using OneDriveFolderRestore.Core.IO;

namespace OneDriveFolderRestore.Core.Discovery;

/// <summary>
/// Works out, without changing anything, which personal folders have files sitting inside OneDrive
/// and where they would go back to on the PC.
/// </summary>
public sealed class FolderDiscovery(
    IShellEnvironment shell,
    IOneDriveConfigurationReader configurationReader,
    IFileSystem fileSystem)
{
    public DiscoveryResult Discover()
    {
        var config = configurationReader.Read();
        var running = shell.IsOneDriveProcessRunning();
        var global = new List<Finding>();
        if (!running)
        {
            global.Add(new Finding(FindingCode.OneDriveNotRunning));
        }

        foreach (var policy in config.Policies.Where(p => !p.IsKnownFolderMovePolicy))
        {
            global.Add(new Finding(FindingCode.OtherOneDrivePolicyPresent, $"{policy.Hive}\\{policy.KeyPath}\\{policy.Name}"));
        }

        var folders = new List<FolderPair>();
        foreach (var kind in KnownFolderKinds.All)
        {
            var destination = Path.Combine(shell.UserProfilePath, kind.DefaultFolderName());
            var current = shell.GetKnownFolderPath(kind);
            var currentAccount = current is null ? null : FindAccount(config, current);

            if (current is not null && currentAccount is not null)
            {
                folders.Add(Build(kind, current, destination, FolderState.RedirectedToOneDrive, currentAccount, config));
                continue;
            }

            foreach (var account in config.Accounts)
            {
                var leftover = Path.Combine(account.RootPath, kind.DefaultFolderName());
                if (fileSystem.DirectoryExists(leftover))
                {
                    folders.Add(Build(kind, leftover, destination, FolderState.LeftoverInOneDrive, account, config));
                }
            }
        }

        return new DiscoveryResult(folders, config, running, global);
    }

    /// <summary>Builds a pair from paths the user chose. The same safety checks apply.</summary>
    public FolderPair CreateManual(string sourcePath, string destinationPath)
    {
        var config = configurationReader.Read();
        var account = FindAccount(config, sourcePath);
        return Build(null, sourcePath, destinationPath, FolderState.Manual, account, config);
    }

    private FolderPair Build(
        KnownFolderKind? kind,
        string source,
        string destination,
        FolderState state,
        OneDriveAccount? account,
        OneDriveConfiguration config)
    {
        var findings = new List<Finding>();
        if (account is { IsBusiness: true })
        {
            findings.Add(new Finding(FindingCode.BusinessAccountNotSupported, account.Id));
        }

        foreach (var policy in config.Policies.Where(p => p.IsKnownFolderMovePolicy))
        {
            findings.Add(new Finding(FindingCode.ManagedByPolicyNotSupported, $"{policy.Hive}\\{policy.KeyPath}\\{policy.Name}"));
        }

        if (PathUtil.Overlap(source, destination))
        {
            findings.Add(new Finding(FindingCode.SourceAndDestinationOverlap));
        }

        if (!fileSystem.DirectoryExists(source))
        {
            findings.Add(new Finding(FindingCode.SourceMissing, source));
        }

        if (state == FolderState.RedirectedToOneDrive)
        {
            findings.Add(new Finding(FindingCode.StillRedirectedToOneDrive));
        }
        else if (state == FolderState.LeftoverInOneDrive)
        {
            findings.Add(new Finding(FindingCode.LeftoverAfterBackupTurnedOff));
        }

        if (!fileSystem.DirectoryExists(destination))
        {
            findings.Add(new Finding(FindingCode.DestinationWillBeCreated, destination));
        }

        return new FolderPair(kind, PathUtil.Normalize(source), PathUtil.Normalize(destination), state, account, findings);
    }

    private static OneDriveAccount? FindAccount(OneDriveConfiguration config, string path) =>
        config.Accounts
            .Where(a => PathUtil.IsUnder(path, a.RootPath))
            .OrderByDescending(a => a.RootPath.Length)
            .FirstOrDefault();
}
