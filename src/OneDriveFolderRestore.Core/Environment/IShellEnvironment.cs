namespace OneDriveFolderRestore.Core.Environment;

/// <summary>Read-only view of the user's Windows shell configuration.</summary>
public interface IShellEnvironment
{
    string UserProfilePath { get; }

    /// <summary>Current location of a known folder, as Explorer resolves it. Null if unknown.</summary>
    string? GetKnownFolderPath(KnownFolderKind kind);

    bool IsOneDriveProcessRunning();
}
