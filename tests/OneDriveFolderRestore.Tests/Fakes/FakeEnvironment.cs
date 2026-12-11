using OneDriveFolderRestore.Core.Environment;

namespace OneDriveFolderRestore.Tests.Fakes;

internal sealed class FakeShell : IShellEnvironment
{
    public string UserProfilePath { get; set; } = @"C:\Users\an";

    public Dictionary<KnownFolderKind, string> KnownFolders { get; } = [];

    public bool OneDriveRunning { get; set; } = true;

    public string? GetKnownFolderPath(KnownFolderKind kind) =>
        KnownFolders.TryGetValue(kind, out var p) ? p : Path.Combine(UserProfilePath, kind.DefaultFolderName());

    public bool IsOneDriveProcessRunning() => OneDriveRunning;
}

internal sealed class FakeConfigReader : IOneDriveConfigurationReader
{
    public List<OneDriveAccount> Accounts { get; } = [];

    public List<OneDrivePolicy> Policies { get; } = [];

    public OneDriveConfiguration Read() => new(Accounts, Policies);
}
