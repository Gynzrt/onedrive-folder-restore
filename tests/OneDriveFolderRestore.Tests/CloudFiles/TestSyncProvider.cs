using System.Collections.Concurrent;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;

namespace OneDriveFolderRestore.Tests.CloudFiles;

/// <summary>
/// A tiny cloud sync provider built on the real Windows Cloud Files API, the mechanism behind
/// OneDrive Files On-Demand. It creates genuine dehydrated placeholders in a temporary folder and
/// serves their content from memory when Windows asks for it. No OneDrive account is involved.
/// </summary>
internal sealed unsafe class TestSyncProvider : IDisposable
{
    private static readonly ConcurrentDictionary<string, byte[]> Contents = new();
    private static int fetchCount;

    private readonly string root;
    private long connectionKey;
    private bool registered;

    private TestSyncProvider(string root) => this.root = root;

    public static int FetchCount => Volatile.Read(ref fetchCount);

    public string Root => root;

    /// <summary>Returns null (with a reason) when the platform does not allow a sync root here.</summary>
    public static TestSyncProvider? TryCreate(string root, out string? reason)
    {
        Directory.CreateDirectory(root);
        var provider = new TestSyncProvider(root);
        var hr = provider.Register();
        if (hr < 0)
        {
            reason = $"CfRegisterSyncRoot failed: 0x{hr:X8}";
            return null;
        }

        hr = provider.Connect();
        if (hr < 0)
        {
            provider.Dispose();
            reason = $"CfConnectSyncRoot failed: 0x{hr:X8}";
            return null;
        }

        reason = null;
        return provider;
    }

    public string AddPlaceholder(string fileName, byte[] content, DateTime lastWriteUtc)
    {
        var identity = Guid.NewGuid().ToString("N");
        Contents[identity] = content;
        var identityBytes = Encoding.Unicode.GetBytes(identity);
        fixed (char* name = fileName)
        fixed (byte* id = identityBytes)
        {
            var info = new CfApi.PlaceholderCreateInfo
            {
                RelativeFileName = name,
                FileIdentity = id,
                FileIdentityLength = (uint)identityBytes.Length,
                Flags = CfApi.PlaceholderCreateFlagMarkInSync,
                FsMetadata = new CfApi.FsMetadata
                {
                    CreationTime = lastWriteUtc.ToFileTimeUtc(),
                    LastAccessTime = lastWriteUtc.ToFileTimeUtc(),
                    LastWriteTime = lastWriteUtc.ToFileTimeUtc(),
                    ChangeTime = lastWriteUtc.ToFileTimeUtc(),
                    FileAttributes = (uint)FileAttributes.Normal,
                    FileSize = content.Length,
                },
            };
            var hr = CfApi.CfCreatePlaceholders(root, &info, 1, 0, out _);
            Marshal.ThrowExceptionForHR(hr);
            Marshal.ThrowExceptionForHR(info.Result);
        }

        return Path.Combine(root, fileName);
    }

    /// <summary>Simulates the sync client being closed.</summary>
    public void Disconnect()
    {
        if (connectionKey != 0)
        {
            _ = CfApi.CfDisconnectSyncRoot(connectionKey);
            connectionKey = 0;
        }
    }

    public void Dispose()
    {
        Disconnect();
        if (registered)
        {
            _ = CfApi.CfUnregisterSyncRoot(root);
            registered = false;
        }
    }

    private int Register()
    {
        var identity = Encoding.Unicode.GetBytes("ofr-test-root");
        fixed (char* name = "OfrTestProvider")
        fixed (char* version = "1.0")
        fixed (byte* id = identity)
        {
            var registration = new CfApi.SyncRegistration
            {
                StructSize = (uint)sizeof(CfApi.SyncRegistration),
                ProviderName = name,
                ProviderVersion = version,
                SyncRootIdentity = id,
                SyncRootIdentityLength = (uint)identity.Length,
                ProviderId = new Guid("6C3B1F1E-6F5B-4C1C-9E39-0F4B5D6A7C21"),
            };
            var policies = new CfApi.SyncPolicies
            {
                StructSize = (uint)sizeof(CfApi.SyncPolicies),
                HydrationPrimary = CfApi.HydrationPolicyFull,
                PopulationPrimary = CfApi.PopulationPolicyAlwaysFull,
            };
            var hr = CfApi.CfRegisterSyncRoot(root, &registration, &policies, 0);
            registered = hr >= 0;
            return hr;
        }
    }

    private int Connect()
    {
        var table = stackalloc CfApi.CallbackRegistration[2];
        table[0] = new CfApi.CallbackRegistration
        {
            Type = CfApi.CallbackTypeFetchData,
            Callback = (IntPtr)(delegate* unmanaged[Stdcall]<CfApi.CallbackInfo*, CfApi.FetchDataParameters*, void>)&OnFetchData,
        };
        table[1] = new CfApi.CallbackRegistration { Type = CfApi.CallbackTypeNone, Callback = IntPtr.Zero };
        return CfApi.CfConnectSyncRoot(root, table, null, 0, out connectionKey);
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
    private static void OnFetchData(CfApi.CallbackInfo* info, CfApi.FetchDataParameters* parameters)
    {
        Interlocked.Increment(ref fetchCount);
        var identity = new string((char*)info->FileIdentity, 0, (int)(info->FileIdentityLength / 2));
        var found = Contents.TryGetValue(identity, out var content);
        var offset = parameters->RequiredFileOffset;
        var length = found ? Math.Min(parameters->RequiredLength, content!.Length - offset) : parameters->RequiredLength;

        fixed (byte* data = found ? content : new byte[1])
        {
            var op = new CfApi.OperationInfo
            {
                StructSize = (uint)sizeof(CfApi.OperationInfo),
                Type = CfApi.OperationTypeTransferData,
                ConnectionKey = info->ConnectionKey,
                TransferKey = info->TransferKey,
                RequestKey = info->RequestKey,
            };
            var p = new CfApi.TransferDataParameters
            {
                ParamSize = 40,
                CompletionStatus = found ? 0 : CfApi.StatusUnsuccessful,
                Buffer = found ? data + offset : null,
                Offset = offset,
                Length = length,
            };
            _ = CfApi.CfExecute(&op, &p);
        }
    }
}
