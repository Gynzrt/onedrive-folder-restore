using System.Diagnostics;
using System.Runtime.InteropServices;

namespace OneDriveFolderRestore.Core.Environment;

/// <summary>Reads known folder locations through the Shell API. Never changes them.</summary>
public sealed partial class WindowsShellEnvironment : IShellEnvironment
{
    private const uint KfFlagDontVerify = 0x00004000;

    public string UserProfilePath { get; } =
        System.Environment.GetFolderPath(System.Environment.SpecialFolder.UserProfile);

    public string? GetKnownFolderPath(KnownFolderKind kind)
    {
        var id = kind.KnownFolderId();
        var hr = SHGetKnownFolderPath(in id, KfFlagDontVerify, IntPtr.Zero, out var pathPtr);
        try
        {
            return hr == 0 ? Marshal.PtrToStringUni(pathPtr) : null;
        }
        finally
        {
            Marshal.FreeCoTaskMem(pathPtr);
        }
    }

    public bool IsOneDriveProcessRunning()
    {
        var processes = Process.GetProcessesByName("OneDrive");
        try
        {
            return processes.Length > 0;
        }
        finally
        {
            foreach (var p in processes)
            {
                p.Dispose();
            }
        }
    }

    [LibraryImport("shell32.dll")]
    private static partial int SHGetKnownFolderPath(in Guid rfid, uint dwFlags, IntPtr hToken, out IntPtr ppszPath);
}
