namespace OneDriveFolderRestore.Core.Discovery;

/// <summary>Machine-readable messages. User interfaces translate the code into their language.</summary>
public enum FindingCode
{
    // Blocking: the folder will not be processed.
    BusinessAccountNotSupported,
    ManagedByPolicyNotSupported,
    SourceAndDestinationOverlap,
    SourceMissing,

    // Informational / warnings.
    StillRedirectedToOneDrive,
    LeftoverAfterBackupTurnedOff,
    OneDriveNotRunning,
    OtherOneDrivePolicyPresent,
    DestinationWillBeCreated,
}

public sealed record Finding(FindingCode Code, string? Detail = null)
{
    public bool IsBlocking => Code is FindingCode.BusinessAccountNotSupported
        or FindingCode.ManagedByPolicyNotSupported
        or FindingCode.SourceAndDestinationOverlap
        or FindingCode.SourceMissing;
}
