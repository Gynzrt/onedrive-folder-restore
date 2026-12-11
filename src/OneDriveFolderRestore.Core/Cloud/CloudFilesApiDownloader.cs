using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace OneDriveFolderRestore.Core.Cloud;

/// <summary>
/// Downloads ("hydrates") a placeholder through the Windows Cloud Files API, the same mechanism
/// Explorer uses for "Always keep on this device". The sync client (OneDrive) must be running.
/// This does not change OneDrive settings or the folder's sync state; it only fetches the file's data.
/// </summary>
public sealed partial class CloudFilesApiDownloader : ICloudFileDownloader
{
    private const long CfEof = -1;

    public void Download(string path, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using var handle = File.OpenHandle(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        using var registration = cancellationToken.Register(static state =>
        {
            // Aborts the blocking call on this thread's handle when the user cancels.
            _ = CancelIoEx((SafeFileHandle)state!, IntPtr.Zero);
        }, handle);

        var hr = CfHydratePlaceholder(handle, 0, CfEof, 0, IntPtr.Zero);
        cancellationToken.ThrowIfCancellationRequested();
        if (hr < 0)
        {
            var message = Marshal.GetExceptionForHR(hr)?.Message ?? $"HRESULT 0x{hr:X8}";
            throw new CloudDownloadException($"Could not download '{path}': {message}", hr);
        }
    }

    [LibraryImport("cldapi.dll")]
    private static partial int CfHydratePlaceholder(SafeFileHandle fileHandle, long startingOffset, long length, int hydrateFlags, IntPtr overlapped);

    [LibraryImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool CancelIoEx(SafeFileHandle handle, IntPtr overlapped);
}
