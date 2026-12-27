using System.ComponentModel;
using System.IO.Pipes;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Text;
using Microsoft.Win32.SafeHandles;

namespace ClassIsland.Suite.Protocol.Transport;

[SupportedOSPlatform("windows")]
public sealed class WindowsNamedPipeSuiteServerTransport : ISuiteServerTransport
{
    private const uint PipeAccessDuplex = 0x00000003;
    private const uint FileFlagFirstPipeInstance = 0x00080000;
    private const uint FileFlagOverlapped = 0x40000000;
    private const uint PipeTypeByte = 0x00000000;
    private const uint PipeReadModeByte = 0x00000000;
    private const uint PipeWait = 0x00000000;
    private const uint PipeRejectRemoteClients = 0x00000008;
    private const uint PipeUnlimitedInstances = 255;
    private const uint PipeBufferSize = 65536;
    private const uint SddlRevision1 = 1;

    private readonly string _currentUserSid;
    private int _isFirstInstance = 1;
    private int _disposed;

    public string EndpointName { get; }
    public bool HostHasUIAccess { get; }

    public WindowsNamedPipeSuiteServerTransport(string? pipeName = null)
    {
        var selfIdentity = WindowsProcessSecurityHelper.InspectCurrentProcess();
        _currentUserSid = selfIdentity.UserSid;
        HostHasUIAccess = selfIdentity.HasUIAccess;
        EndpointName = pipeName ?? SuiteProtocolConstants.GetWindowsPipeName(userSid: _currentUserSid);
    }

    public async Task<SuiteAcceptedConnection> AcceptAsync(CancellationToken cancellationToken)
    {
        while (true)
        {
            ObjectDisposedException.ThrowIf(Volatile.Read(ref _disposed) != 0, this);
            cancellationToken.ThrowIfCancellationRequested();

            var isFirst = Interlocked.Exchange(ref _isFirstInstance, 0) == 1;
            var serverStream = CreateSecuredPipeServerStream(isFirst);
            try
            {
                await serverStream.WaitForConnectionAsync(cancellationToken).ConfigureAwait(false);
                var identity = WindowsProcessSecurityHelper.InspectNamedPipeClient(serverStream.SafePipeHandle);

                // 严格拒绝非当前登录用户 SID 发起的连接。
                if (!string.Equals(identity.UserSid, _currentUserSid, StringComparison.OrdinalIgnoreCase))
                {
                    serverStream.Dispose();
                    continue;
                }

                return new SuiteAcceptedConnection(serverStream, identity);
            }
            catch
            {
                serverStream.Dispose();
                throw;
            }
        }
    }

    private NamedPipeServerStream CreateSecuredPipeServerStream(bool enforceFirstInstance)
    {
        var fullPipePath = $@"\\.\pipe\{EndpointName}";
        // DACL 拒绝网络访问（NU）、放行当前用户完全控制与管理员读写；
        // UIAccess 模式下附加 Medium 完整性标签，保证同用户普通权限套件可正常接入。
        var sddl = HostHasUIAccess
            ? $"D:(D;;GA;;;NU)(A;;GA;;;{_currentUserSid})(A;;GRGW;;;BA)S:(ML;;NW;;;ME)"
            : $"D:(D;;GA;;;NU)(A;;GA;;;{_currentUserSid})(A;;GRGW;;;BA)";

        if (!ConvertStringSecurityDescriptorToSecurityDescriptorW(sddl, SddlRevision1, out var sdPtr, out _))
        {
            // 若无设置 SACL 强制标签权限，退回仅含 DACL 的安全描述符。
            var fallbackSddl = $"D:(D;;GA;;;NU)(A;;GA;;;{_currentUserSid})(A;;GRGW;;;BA)";
            if (!ConvertStringSecurityDescriptorToSecurityDescriptorW(fallbackSddl, SddlRevision1, out sdPtr, out _))
            {
                throw new Win32Exception(Marshal.GetLastWin32Error(), "Failed to build Named Pipe security descriptor.");
            }
        }

        try
        {
            var sa = new SecurityAttributes
            {
                Length = Marshal.SizeOf<SecurityAttributes>(),
                SecurityDescriptor = sdPtr,
                InheritHandle = false
            };

            var openMode = PipeAccessDuplex | FileFlagOverlapped | (enforceFirstInstance ? FileFlagFirstPipeInstance : 0u);
            var pipeMode = PipeTypeByte | PipeReadModeByte | PipeWait | PipeRejectRemoteClients;

            var handle = CreateNamedPipeW(
                fullPipePath,
                openMode,
                pipeMode,
                PipeUnlimitedInstances,
                PipeBufferSize,
                PipeBufferSize,
                0,
                ref sa);

            if (handle.IsInvalid)
            {
                var err = Marshal.GetLastWin32Error();
                handle.Dispose();
                throw new Win32Exception(err, $"Failed to create named pipe '{fullPipePath}' (firstInstance={enforceFirstInstance}).");
            }

            return new NamedPipeServerStream(PipeDirection.InOut, isAsync: true, isConnected: false, handle);
        }
        finally
        {
            if (sdPtr != nint.Zero)
            {
                LocalFree(sdPtr);
            }
        }
    }

    public ValueTask DisposeAsync()
    {
        Interlocked.Exchange(ref _disposed, 1);
        return ValueTask.CompletedTask;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct SecurityAttributes
    {
        public int Length;
        public nint SecurityDescriptor;
        [MarshalAs(UnmanagedType.Bool)]
        public bool InheritHandle;
    }

    [DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool ConvertStringSecurityDescriptorToSecurityDescriptorW(
        string stringSecurityDescriptor,
        uint stringSdRevision,
        out nint securityDescriptor,
        out uint securityDescriptorSize);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern SafePipeHandle CreateNamedPipeW(
        string lpName,
        uint dwOpenMode,
        uint dwPipeMode,
        uint nMaxInstances,
        uint nOutBufferSize,
        uint nInBufferSize,
        uint nDefaultTimeOut,
        ref SecurityAttributes lpSecurityAttributes);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern nint LocalFree(nint hMem);
}

[SupportedOSPlatform("windows")]
public sealed class WindowsNamedPipeSuiteClientTransport : ISuiteClientTransport
{
    public string EndpointName { get; }

    public WindowsNamedPipeSuiteClientTransport(string? pipeName = null)
    {
        EndpointName = pipeName ?? SuiteProtocolConstants.GetWindowsPipeName(
            userSid: WindowsProcessSecurityHelper.InspectCurrentProcess().UserSid);
    }

    public async Task<Stream> ConnectAsync(TimeSpan timeout, CancellationToken cancellationToken)
    {
        var client = new NamedPipeClientStream(
            ".",
            EndpointName,
            PipeDirection.InOut,
            PipeOptions.Asynchronous);

        try
        {
            var timeoutMs = timeout == Timeout.InfiniteTimeSpan
                ? Timeout.Infinite
                : Math.Max(1, (int)Math.Min(int.MaxValue, timeout.TotalMilliseconds));
            await client.ConnectAsync(timeoutMs, cancellationToken).ConfigureAwait(false);
            return client;
        }
        catch
        {
            client.Dispose();
            throw;
        }
    }
}

[SupportedOSPlatform("windows")]
public static class WindowsProcessSecurityHelper
{
    private const uint ProcessQueryLimitedInformation = 0x1000;
    private const uint TokenQuery = 0x0008;
    private const int TokenUserClass = 1;
    private const int TokenElevationClass = 20;
    private const int TokenUIAccessClass = 26;

    public static SuitePeerIdentity InspectCurrentProcess()
    {
        var pid = Environment.ProcessId;
        var currentHandle = GetCurrentProcess();
        return InspectProcessHandle(pid, currentHandle);
    }

    public static SuitePeerIdentity InspectNamedPipeClient(SafePipeHandle pipeHandle)
    {
        if (!GetNamedPipeClientProcessId(pipeHandle, out var clientPid) || clientPid == 0)
        {
            throw new Win32Exception(Marshal.GetLastWin32Error(), "Unable to identify named pipe client process.");
        }

        var hProcess = OpenProcess(ProcessQueryLimitedInformation, false, clientPid);
        if (hProcess == nint.Zero)
        {
            throw new Win32Exception(Marshal.GetLastWin32Error(), $"Unable to open client process {clientPid} for verification.");
        }

        try
        {
            return InspectProcessHandle((int)clientPid, hProcess);
        }
        finally
        {
            CloseHandle(hProcess);
        }
    }

    private static SuitePeerIdentity InspectProcessHandle(int pid, nint processHandle)
    {
        if (!OpenProcessToken(processHandle, TokenQuery, out var hToken))
        {
            throw new Win32Exception(Marshal.GetLastWin32Error(), $"Unable to open process token for PID {pid}.");
        }

        try
        {
            var userSid = QueryTokenUserSid(hToken);
            var hasUIAccess = QueryTokenDword(hToken, TokenUIAccessClass) != 0;
            var isElevated = QueryTokenDword(hToken, TokenElevationClass) != 0;
            var exePath = QueryProcessImagePath(processHandle);
            return new SuitePeerIdentity(pid, userSid, exePath, hasUIAccess, isElevated);
        }
        finally
        {
            CloseHandle(hToken);
        }
    }

    private static string QueryTokenUserSid(nint tokenHandle)
    {
        GetTokenInformation(tokenHandle, TokenUserClass, nint.Zero, 0, out var needed);
        if (needed == 0)
        {
            throw new Win32Exception(Marshal.GetLastWin32Error(), "Failed to query TokenUser size.");
        }

        var buffer = Marshal.AllocHGlobal((int)needed);
        try
        {
            if (!GetTokenInformation(tokenHandle, TokenUserClass, buffer, needed, out _))
            {
                throw new Win32Exception(Marshal.GetLastWin32Error(), "Failed to query TokenUser.");
            }

            var sidPtr = Marshal.ReadIntPtr(buffer);
            if (!ConvertSidToStringSidW(sidPtr, out var sidStringPtr))
            {
                throw new Win32Exception(Marshal.GetLastWin32Error(), "Failed to convert SID to string.");
            }

            try
            {
                return Marshal.PtrToStringUni(sidStringPtr) ?? string.Empty;
            }
            finally
            {
                LocalFree(sidStringPtr);
            }
        }
        finally
        {
            Marshal.FreeHGlobal(buffer);
        }
    }

    private static uint QueryTokenDword(nint tokenHandle, int infoClass)
    {
        var value = 0u;
        var ptr = Marshal.AllocHGlobal(sizeof(uint));
        try
        {
            if (GetTokenInformation(tokenHandle, infoClass, ptr, sizeof(uint), out _))
            {
                value = (uint)Marshal.ReadInt32(ptr);
            }
        }
        finally
        {
            Marshal.FreeHGlobal(ptr);
        }

        return value;
    }

    private static string? QueryProcessImagePath(nint processHandle)
    {
        var capacity = 1024u;
        var sb = new StringBuilder((int)capacity);
        return QueryFullProcessImageNameW(processHandle, 0, sb, ref capacity)
            ? sb.ToString()
            : null;
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetNamedPipeClientProcessId(SafePipeHandle pipe, out uint clientProcessId);

    [DllImport("kernel32.dll")]
    private static extern nint GetCurrentProcess();

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern nint OpenProcess(uint dwDesiredAccess, [MarshalAs(UnmanagedType.Bool)] bool bInheritHandle, uint dwProcessId);

    [DllImport("advapi32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool OpenProcessToken(nint processHandle, uint desiredAccess, out nint tokenHandle);

    [DllImport("advapi32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetTokenInformation(
        nint tokenHandle,
        int tokenInformationClass,
        nint tokenInformation,
        uint tokenInformationLength,
        out uint returnLength);

    [DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool ConvertSidToStringSidW(nint sid, out nint stringSid);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool QueryFullProcessImageNameW(
        nint hProcess,
        uint dwFlags,
        StringBuilder lpExeName,
        ref uint lpdwSize);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool CloseHandle(nint hObject);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern nint LocalFree(nint hMem);
}
