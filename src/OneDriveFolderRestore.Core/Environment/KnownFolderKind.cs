namespace OneDriveFolderRestore.Core.Environment;

public enum KnownFolderKind
{
    Desktop,
    Documents,
    Pictures,
    Music,
    Videos,
}

public static class KnownFolderKinds
{
    public static readonly IReadOnlyList<KnownFolderKind> All =
    [
        KnownFolderKind.Desktop,
        KnownFolderKind.Documents,
        KnownFolderKind.Pictures,
        KnownFolderKind.Music,
        KnownFolderKind.Videos,
    ];

    /// <summary>
    /// Physical folder name inside %USERPROFILE% and inside the OneDrive root. Windows and the
    /// OneDrive client use these English names on disk; Explorer only shows a localized label.
    /// </summary>
    public static string DefaultFolderName(this KnownFolderKind kind) => kind switch
    {
        KnownFolderKind.Desktop => "Desktop",
        KnownFolderKind.Documents => "Documents",
        KnownFolderKind.Pictures => "Pictures",
        KnownFolderKind.Music => "Music",
        KnownFolderKind.Videos => "Videos",
        _ => throw new ArgumentOutOfRangeException(nameof(kind)),
    };

    public static Guid KnownFolderId(this KnownFolderKind kind) => kind switch
    {
        KnownFolderKind.Desktop => new Guid("B4BFCC3A-DB2C-424C-B029-7FE99A87C641"),
        KnownFolderKind.Documents => new Guid("FDD39AD0-238F-46AF-ADB4-6C85480369C7"),
        KnownFolderKind.Pictures => new Guid("33E28130-4E1E-4676-835A-98395C3BC3BB"),
        KnownFolderKind.Music => new Guid("4BD8D571-6D19-48D3-BE97-422220080E43"),
        KnownFolderKind.Videos => new Guid("18989B1D-99B5-455B-841C-AB7C74E4DDFC"),
        _ => throw new ArgumentOutOfRangeException(nameof(kind)),
    };
}
