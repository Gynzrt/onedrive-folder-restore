using OneDriveFolderRestore.Core.Discovery;
using OneDriveFolderRestore.Core.Environment;
using OneDriveFolderRestore.Tests.Fakes;

namespace OneDriveFolderRestore.Tests.Unit;

public class DiscoveryTests
{
    private readonly FakeShell shell = new();
    private readonly FakeConfigReader config = new();
    private readonly FakeFileSystem fs = new();

    private FolderDiscovery Discovery => new(shell, config, fs);

    [Fact]
    public void Folder_redirected_into_personal_OneDrive_is_found_and_supported()
    {
        config.Accounts.Add(new OneDriveAccount("Personal", false, @"C:\Users\an\OneDrive", null));
        shell.KnownFolders[KnownFolderKind.Desktop] = @"C:\Users\an\OneDrive\Desktop";
        fs.AddDirectory(@"C:\Users\an\OneDrive\Desktop");
        fs.AddDirectory(@"C:\Users\an\Desktop");

        var result = Discovery.Discover();

        var desktop = Assert.Single(result.Folders);
        Assert.Equal(KnownFolderKind.Desktop, desktop.Kind);
        Assert.Equal(FolderState.RedirectedToOneDrive, desktop.State);
        Assert.Equal(@"C:\Users\an\OneDrive\Desktop", desktop.SourcePath);
        Assert.Equal(@"C:\Users\an\Desktop", desktop.DestinationPath);
        Assert.True(desktop.IsSupported);
        Assert.Contains(desktop.Findings, f => f.Code == FindingCode.StillRedirectedToOneDrive);
    }

    [Fact]
    public void Leftover_folder_after_backup_was_turned_off_is_found()
    {
        config.Accounts.Add(new OneDriveAccount("Personal", false, @"C:\Users\an\OneDrive", null));
        fs.AddDirectory(@"C:\Users\an\OneDrive\Documents");

        var result = Discovery.Discover();

        var docs = Assert.Single(result.Folders);
        Assert.Equal(FolderState.LeftoverInOneDrive, docs.State);
        Assert.Equal(@"C:\Users\an\Documents", docs.DestinationPath);
        Assert.Contains(docs.Findings, f => f.Code == FindingCode.DestinationWillBeCreated);
    }

    [Fact]
    public void Nothing_is_reported_when_OneDrive_is_not_configured()
    {
        var result = Discovery.Discover();
        Assert.Empty(result.Folders);
    }

    [Fact]
    public void Business_account_is_detected_and_blocked()
    {
        config.Accounts.Add(new OneDriveAccount("Business1", true, @"C:\Users\an\OneDrive - Contoso", null));
        shell.KnownFolders[KnownFolderKind.Documents] = @"C:\Users\an\OneDrive - Contoso\Documents";
        fs.AddDirectory(@"C:\Users\an\OneDrive - Contoso\Documents");

        var docs = Assert.Single(Discovery.Discover().Folders);

        Assert.False(docs.IsSupported);
        Assert.Contains(docs.Findings, f => f.Code == FindingCode.BusinessAccountNotSupported);
    }

    [Fact]
    public void Known_folder_move_policy_blocks_every_folder()
    {
        config.Accounts.Add(new OneDriveAccount("Personal", false, @"C:\Users\an\OneDrive", null));
        config.Policies.Add(new OneDrivePolicy("HKLM", @"SOFTWARE\Policies\Microsoft\OneDrive", "KFMBlockOptOut", "1"));
        shell.KnownFolders[KnownFolderKind.Desktop] = @"C:\Users\an\OneDrive\Desktop";
        fs.AddDirectory(@"C:\Users\an\OneDrive\Desktop");

        var desktop = Assert.Single(Discovery.Discover().Folders);

        Assert.False(desktop.IsSupported);
        Assert.Contains(desktop.Findings, f => f.Code == FindingCode.ManagedByPolicyNotSupported && f.Detail!.EndsWith("KFMBlockOptOut"));
    }

    [Fact]
    public void Unrelated_policy_is_only_a_warning()
    {
        config.Accounts.Add(new OneDriveAccount("Personal", false, @"C:\Users\an\OneDrive", null));
        config.Policies.Add(new OneDrivePolicy("HKLM", @"SOFTWARE\Policies\Microsoft\Windows\OneDrive", "DisableFileSyncNGSC", "1"));
        fs.AddDirectory(@"C:\Users\an\OneDrive\Pictures");

        var result = Discovery.Discover();

        Assert.True(Assert.Single(result.Folders).IsSupported);
        Assert.Contains(result.GlobalFindings, f => f.Code == FindingCode.OtherOneDrivePolicyPresent);
    }

    [Fact]
    public void Overlapping_manual_paths_are_blocked()
    {
        fs.AddDirectory(@"D:\Data");
        var pair = Discovery.CreateManual(@"D:\Data", @"D:\Data\Inside");

        Assert.False(pair.IsSupported);
        Assert.Contains(pair.Findings, f => f.Code == FindingCode.SourceAndDestinationOverlap);
    }

    [Fact]
    public void OneDrive_not_running_is_reported()
    {
        shell.OneDriveRunning = false;
        Assert.Contains(Discovery.Discover().GlobalFindings, f => f.Code == FindingCode.OneDriveNotRunning);
    }
}
