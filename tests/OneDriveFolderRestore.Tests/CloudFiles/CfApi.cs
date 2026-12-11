using System.Runtime.InteropServices;

namespace OneDriveFolderRestore.Tests.CloudFiles;

/// <summary>Minimal Cloud Files API (cldapi.dll) declarations for a test sync provider. x64 layouts.</summary>
internal static unsafe partial class CfApi
{
    public const int CallbackTypeFetchData = 0;
    public const uint CallbackTypeNone = 0xFFFFFFFF;
    public const int OperationTypeTransferData = 0;
    public const ushort HydrationPolicyFull = 2;
    public const ushort PopulationPolicyAlwaysFull = 3;
    public const int PlaceholderCreateFlagMarkInSync = 0x2;
    public const int StatusUnsuccessful = unchecked((int)0xC0000001);

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    public struct SyncRegistration
    {
        public uint StructSize;
        public char* ProviderName;
        public char* ProviderVersion;
        public void* SyncRootIdentity;
        public uint SyncRootIdentityLength;
        public void* FileIdentity;
        public uint FileIdentityLength;
        public Guid ProviderId;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct SyncPolicies
    {
        public uint StructSize;
        public ushort HydrationPrimary;
        public ushort HydrationModifier;
        public ushort PopulationPrimary;
        public ushort PopulationModifier;
        public uint InSync;
        public uint HardLink;
        public uint PlaceholderManagement;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct CallbackRegistration
    {
        public uint Type;
        public IntPtr Callback;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct CallbackInfo
    {
        public uint StructSize;
        public long ConnectionKey;
        public void* CallbackContext;
        public char* VolumeGuidName;
        public char* VolumeDosName;
        public uint VolumeSerialNumber;
        public long SyncRootFileId;
        public void* SyncRootIdentity;
        public uint SyncRootIdentityLength;
        public long FileId;
        public long FileSize;
        public void* FileIdentity;
        public uint FileIdentityLength;
        public char* NormalizedPath;
        public long TransferKey;
        public byte PriorityHint;
        public void* CorrelationVector;
        public void* ProcessInfo;
        public long RequestKey;
    }

    /// <summary>CF_CALLBACK_PARAMETERS.FetchData: the union starts at offset 8 (8-byte aligned).</summary>
    [StructLayout(LayoutKind.Explicit)]
    public struct FetchDataParameters
    {
        [FieldOffset(0)] public uint ParamSize;
        [FieldOffset(8)] public uint Flags;
        [FieldOffset(16)] public long RequiredFileOffset;
        [FieldOffset(24)] public long RequiredLength;
        [FieldOffset(32)] public long OptionalFileOffset;
        [FieldOffset(40)] public long OptionalLength;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct OperationInfo
    {
        public uint StructSize;
        public int Type;
        public long ConnectionKey;
        public long TransferKey;
        public void* CorrelationVector;
        public void* SyncStatus;
        public long RequestKey;
    }

    [StructLayout(LayoutKind.Explicit, Size = 40)]
    public struct TransferDataParameters
    {
        [FieldOffset(0)] public uint ParamSize;
        [FieldOffset(8)] public uint Flags;
        [FieldOffset(12)] public int CompletionStatus;
        [FieldOffset(16)] public void* Buffer;
        [FieldOffset(24)] public long Offset;
        [FieldOffset(32)] public long Length;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct FsMetadata
    {
        public long CreationTime;
        public long LastAccessTime;
        public long LastWriteTime;
        public long ChangeTime;
        public uint FileAttributes;
        public long FileSize;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct PlaceholderCreateInfo
    {
        public char* RelativeFileName;
        public FsMetadata FsMetadata;
        public void* FileIdentity;
        public uint FileIdentityLength;
        public int Flags;
        public int Result;
        public long CreateUsn;
    }

    [LibraryImport("cldapi.dll", StringMarshalling = StringMarshalling.Utf16)]
    public static partial int CfRegisterSyncRoot(string syncRootPath, SyncRegistration* registration, SyncPolicies* policies, int flags);

    [LibraryImport("cldapi.dll", StringMarshalling = StringMarshalling.Utf16)]
    public static partial int CfUnregisterSyncRoot(string syncRootPath);

    [LibraryImport("cldapi.dll", StringMarshalling = StringMarshalling.Utf16)]
    public static partial int CfConnectSyncRoot(string syncRootPath, CallbackRegistration* callbackTable, void* callbackContext, int flags, out long connectionKey);

    [LibraryImport("cldapi.dll")]
    public static partial int CfDisconnectSyncRoot(long connectionKey);

    [LibraryImport("cldapi.dll", StringMarshalling = StringMarshalling.Utf16)]
    public static partial int CfCreatePlaceholders(string baseDirectoryPath, PlaceholderCreateInfo* placeholders, uint count, int flags, out uint entriesProcessed);

    [LibraryImport("cldapi.dll")]
    public static partial int CfExecute(OperationInfo* opInfo, TransferDataParameters* opParams);
}
