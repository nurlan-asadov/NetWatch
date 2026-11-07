using System.ComponentModel;
using System.IO.Pipes;
using System.Runtime.InteropServices;
using System.Security.Principal;
using Microsoft.Win32.SafeHandles;

namespace NetWatch.Infrastructure.Ipc;

public static class LocalPipeFactory
{
    public static NamedPipeServerStream CreateServer(string name, string ownerSid, bool firstInstance, int maximumInstances = 8)
    {
        ValidateName(name);
        if (maximumInstances is < 1 or > 8) throw new ArgumentOutOfRangeException(nameof(maximumInstances));
        var owner = new SecurityIdentifier(ownerSid).Value;
        using var identity = WindowsIdentity.GetCurrent();
        var server = identity.User?.Value ?? throw new UnauthorizedAccessException("Server identity is unavailable.");
        // Server identity may create instances; the owner client may read/write
        // data but does not get FILE_CREATE_PIPE_INSTANCE (0x4). A service must
        // run under its separately provisioned identity, not under the owner UI.
        var sddl = $"D:P(A;;FA;;;SY)(A;;FA;;;BA)(A;;FA;;;{server})(A;;0x0012019B;;;{owner})";
        if (!ConvertStringSecurityDescriptorToSecurityDescriptorW(sddl, 1, out var descriptor, out _))
            throw new Win32Exception(Marshal.GetLastWin32Error(), "Cannot create pipe security descriptor.");
        try
        {
            var attributes = new SecurityAttributes { Length = Marshal.SizeOf<SecurityAttributes>(), Descriptor = descriptor };
            // Byte mode, overlapped, local-only. First instance is held for the
            // endpoint lifetime by the server; it is never a throwaway probe.
            var handle = CreateNamedPipeW("\\\\.\\pipe\\" + name, 3u | 0x40000000u | (firstInstance ? 0x80000u : 0),
                8, (uint)maximumInstances, 65536, 65536, 0, ref attributes);
            if (handle.IsInvalid)
            {
                var error = Marshal.GetLastWin32Error();
                handle.Dispose();
                throw new Win32Exception(error, "Cannot create the local pipe endpoint.");
            }
            try { return new NamedPipeServerStream(PipeDirection.InOut, isAsync: true, isConnected: false, handle); }
            catch { handle.Dispose(); throw; }
        }
        finally { LocalFree(descriptor); }
    }

    public static async Task<NamedPipeClientStream> ConnectAsync(string name, CancellationToken cancellationToken = default)
    {
        ValidateName(name);
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        deadline.CancelAfter(TimeSpan.FromSeconds(5));
        while (true)
        {
            deadline.Token.ThrowIfCancellationRequested();
            // Specific data rights, not GENERIC_WRITE: the latter implicitly
            // includes pipe-instance creation and defeats the intended DACL.
            var handle = CreateFileW("\\\\.\\pipe\\" + name, 0x00100083, 0, IntPtr.Zero, 3,
                0x40000000u | 0x00100000u | 0x00020000u, IntPtr.Zero);
            if (!handle.IsInvalid)
            {
                try { return new NamedPipeClientStream(PipeDirection.InOut, isAsync: true, isConnected: true, handle); }
                catch { handle.Dispose(); throw; }
            }
            var error = Marshal.GetLastWin32Error();
            handle.Dispose();
            if (error is not (2 or 231)) throw new Win32Exception(error, "Cannot connect to the local pipe endpoint.");
            await Task.Delay(100, deadline.Token);
        }
    }

    private static void ValidateName(string name)
    {
        if (string.IsNullOrEmpty(name) || name.Length > 128 || name.Any(c => !char.IsAsciiLetterOrDigit(c) && c is not ('.' or '-' or '_')))
            throw new ArgumentException("Only bounded local pipe names are accepted.", nameof(name));
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct SecurityAttributes { public int Length; public IntPtr Descriptor; [MarshalAs(UnmanagedType.Bool)] public bool InheritHandle; }

    [DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true, ExactSpelling = true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool ConvertStringSecurityDescriptorToSecurityDescriptorW(string text, uint revision, out IntPtr descriptor, out uint size);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true, ExactSpelling = true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static extern SafePipeHandle CreateNamedPipeW(string name, uint openMode, uint pipeMode, uint maximumInstances, uint outBuffer, uint inBuffer, uint timeout, ref SecurityAttributes attributes);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true, ExactSpelling = true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static extern SafePipeHandle CreateFileW(string name, uint access, uint share, IntPtr attributes, uint creation, uint flags, IntPtr template);

    [DllImport("kernel32.dll", ExactSpelling = true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static extern IntPtr LocalFree(IntPtr memory);
}
