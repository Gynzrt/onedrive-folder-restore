using OneDriveFolderRestore.Core.Environment;

namespace OneDriveFolderRestore.Core.Discovery;

public enum FolderState
{
    /// <summary>The known folder currently points into OneDrive.</summary>
    RedirectedToOneDrive,

    /// <summary>The known folder points back to the PC, but files were left in the OneDrive copy.</summary>
    LeftoverInOneDrive,

    /// <summary>Source and destination were given explicitly by the user.</summary>
    Manual,
}

/// <summary>One folder to bring back: files in <see cref="SourcePath"/> are copied to <see cref="DestinationPath"/>.</summary>
public sealed record FolderPair(
    KnownFolderKind? Kind,
    string SourcePath,
    string DestinationPath,
    FolderState State,
    OneDriveAccount? Account,
    IReadOnlyList<Finding> Findings)
{
    public bool IsSupported => !Findings.Any(f => f.IsBlocking);

    public string Label => Kind?.ToString() ?? Path.GetFileName(SourcePath.TrimEnd('\\', '/'));
}

public sealed record DiscoveryResult(
    IReadOnlyList<FolderPair> Folders,
    OneDriveConfiguration Configuration,
    bool OneDriveRunning,
    IReadOnlyList<Finding> GlobalFindings);
