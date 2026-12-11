namespace OneDriveFolderRestore.Core.Environment;

/// <summary>A OneDrive account configured for the current Windows user.</summary>
/// <param name="Id">Registry key name, e.g. "Personal" or "Business1".</param>
/// <param name="IsBusiness">Work or school account (OneDrive for Business).</param>
/// <param name="RootPath">Local OneDrive folder of this account.</param>
public sealed record OneDriveAccount(string Id, bool IsBusiness, string RootPath, string? DisplayName);

/// <summary>A value found under a OneDrive Group Policy registry key.</summary>
public sealed record OneDrivePolicy(string Hive, string KeyPath, string Name, string Value)
{
    /// <summary>
    /// Policies that let an administrator move or lock known folders. Their presence means the
    /// folders are managed by an organization, which is out of scope for this tool.
    /// </summary>
    public static readonly IReadOnlySet<string> KnownFolderMovePolicyNames =
        new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "KFMSilentOptIn",
            "KFMSilentOptInWithNotification",
            "KFMSilentOptInDesktop",
            "KFMSilentOptInDocuments",
            "KFMSilentOptInPictures",
            "KFMOptInWithWizard",
            "KFMBlockOptOut",
            "KFMBlockOptIn",
        };

    public bool IsKnownFolderMovePolicy => KnownFolderMovePolicyNames.Contains(Name);
}

public sealed record OneDriveConfiguration(
    IReadOnlyList<OneDriveAccount> Accounts,
    IReadOnlyList<OneDrivePolicy> Policies)
{
    public static readonly OneDriveConfiguration Empty = new([], []);

    public bool HasKnownFolderMovePolicy => Policies.Any(p => p.IsKnownFolderMovePolicy);
}

public interface IOneDriveConfigurationReader
{
    OneDriveConfiguration Read();
}
