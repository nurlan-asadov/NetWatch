using System.IO.Pipes;
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Text;
using Microsoft.Win32.SafeHandles;

namespace NetWatch.Infrastructure.Ipc;

public sealed class ScmServicePeerVerifier : IServicePeerVerifier
{
    public IDisposable Verify(NamedPipeClientStream connectedPipe)
    {
        ArgumentNullException.ThrowIfNull(connectedPipe);
        try { return VerifyCore(connectedPipe); }
        catch (Exception exception) when (exception is Win32Exception or UnauthorizedAccessException or IdentityNotMappedException or ArgumentException)
        { throw new IOException("The connected endpoint is not a verified protected NetWatch service."); }
    }
    private static SafeProcessHandle VerifyCore(NamedPipeClientStream pipe)
    {
        using var manager = OpenSCManagerW(null, null, 1);
        if (manager.IsInvalid) throw new IOException("Local service manager is unavailable.");
        using var service = OpenServiceW(manager, "NetWatch", 4);
        if (service.IsInvalid) throw new IOException("NetWatch service is not installed or accessible.");
        var status = Status(service);
        if (status.State != 4 || status.Pid == 0 || !GetNamedPipeServerProcessId(pipe.SafePipeHandle, out var pid) || pid != status.Pid)
            throw new IOException("Pipe peer does not match the running service.");
        var process = OpenProcess(0x00101000, false, pid);
        try
        {
            if (process.IsInvalid) throw new IOException("Service process cannot be verified.");
            var image = new StringBuilder(32768);
            var length = (uint)image.Capacity;
            if (!QueryFullProcessImageNameW(process, 0, image, ref length)) throw new IOException("Service image is unavailable.");
            var expected = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "NetWatch", "NetWatch.exe");
            if (!string.Equals(Path.GetFullPath(image.ToString()), expected, StringComparison.OrdinalIgnoreCase))
                throw new IOException("Service image is not in the expected installed location.");
            RequireProtectedImage(expected);
            if (!OpenProcessToken(process, 8, out var token)) throw new IOException("Service token is unavailable.");
            using (token)
            using (var identity = new WindowsIdentity(token.DangerousGetHandle()))
            {
                if (identity.User?.Value != "S-1-5-18" && identity.User !=
                    (SecurityIdentifier)new NTAccount("NT SERVICE", "NetWatch").Translate(typeof(SecurityIdentifier)))
                    throw new IOException("Service identity does not match the supported installation policy.");
            }
            if (WaitForSingleObject(process, 0) != 258 || Status(service).Pid != pid ||
                !GetNamedPipeServerProcessId(pipe.SafePipeHandle, out var rechecked) || rechecked != pid)
                throw new IOException("Service identity changed during verification.");
            return process; // Keep the checked process object alive for this session.
        }
        catch { process.Dispose(); throw; }
    }

    private static void RequireProtectedImage(string path)
    {
        var trusted = new HashSet<string>(StringComparer.Ordinal) { "S-1-5-18", "S-1-5-32-544",
            ((SecurityIdentifier)new NTAccount("NT SERVICE", "TrustedInstaller").Translate(typeof(SecurityIdentifier))).Value };
        var file = new FileInfo(path);
        if ((file.Attributes & FileAttributes.ReparsePoint) != 0) throw new IOException("Service image is a reparse point.");
        var allWrites = FileSystemRights.Write | FileSystemRights.Delete | FileSystemRights.DeleteSubdirectoriesAndFiles |
            FileSystemRights.ChangePermissions | FileSystemRights.TakeOwnership;
        CheckAcl(file.GetAccessControl(AccessControlSections.Owner | AccessControlSections.Access), allWrites, trusted);
        // Existing DLLs/configuration can retain explicit weak ACLs even when
        // their parent is protected. Certify the complete bounded payload.
        var pending = new Stack<(DirectoryInfo Directory, int Depth)>();
        pending.Push((file.Directory!, 0));
        var checkedObjects = 0;
        while (pending.TryPop(out var work))
        {
            if (work.Depth > 32) throw new IOException("Service payload exceeds its depth limit.");
            foreach (var item in work.Directory.EnumerateFileSystemInfos())
            {
                if (++checkedObjects > 4096 || (item.Attributes & FileAttributes.ReparsePoint) != 0)
                    throw new IOException("Service payload contains a link or exceeds its size limit.");
                if (item is DirectoryInfo child)
                {
                    CheckAcl(child.GetAccessControl(AccessControlSections.Owner | AccessControlSections.Access), allWrites, trusted);
                    pending.Push((child, work.Depth + 1));
                }
                else if (item is FileInfo dependency)
                    CheckAcl(dependency.GetAccessControl(AccessControlSections.Owner | AccessControlSections.Access), allWrites, trusted);
                else throw new IOException("Service payload contains an unsupported object.");
            }
        }
        for (var directory = file.Directory; directory is not null; directory = directory.Parent)
        {
            if ((directory.Attributes & FileAttributes.ReparsePoint) != 0) throw new IOException("Service parent is a reparse point.");
            var forbidden = directory.FullName == file.DirectoryName ? allWrites :
                FileSystemRights.DeleteSubdirectoriesAndFiles | FileSystemRights.ChangePermissions | FileSystemRights.TakeOwnership | FileSystemRights.Delete;
            CheckAcl(directory.GetAccessControl(AccessControlSections.Owner | AccessControlSections.Access), forbidden, trusted);
        }
    }
    private static void CheckAcl(FileSystemSecurity security, FileSystemRights forbidden, HashSet<string> trusted)
    {
        if (new RawSecurityDescriptor(security.GetSecurityDescriptorBinaryForm(), 0).DiscretionaryAcl is null)
            throw new IOException("A service payload object has no restrictive access list.");
        if (security.GetOwner(typeof(SecurityIdentifier)) is not SecurityIdentifier owner || !trusted.Contains(owner.Value))
            throw new IOException("Service payload owner is not trusted.");
        foreach (FileSystemAccessRule rule in security.GetAccessRules(true, true, typeof(SecurityIdentifier)))
            if (rule.AccessControlType == AccessControlType.Allow && (rule.PropagationFlags & PropagationFlags.InheritOnly) == 0 &&
                (rule.FileSystemRights & forbidden) != 0 && !trusted.Contains(((SecurityIdentifier)rule.IdentityReference).Value))
                throw new IOException("Service payload or parent permits untrusted replacement.");
    }
    private static ServiceStatus Status(ScmHandle service)
    {
        if (!QueryServiceStatusEx(service, 0, out var status, (uint)Marshal.SizeOf<ServiceStatus>(), out _))
            throw new IOException("Cannot confirm running service identity.");
        return status;
    }
    [StructLayout(LayoutKind.Sequential)]
    private struct ServiceStatus { public uint Type, State, Accepted, Win32Exit, ServiceExit, CheckPoint, WaitHint, Pid, Flags; }
    private sealed class ScmHandle : SafeHandleZeroOrMinusOneIsInvalid
    {
        public ScmHandle() : base(true) { }
        protected override bool ReleaseHandle() => CloseServiceHandle(handle);
    }
    [DllImport("advapi32.dll", CharSet = CharSet.Unicode, ExactSpelling = true, SetLastError = true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static extern ScmHandle OpenSCManagerW(string? machine, string? database, uint access);
    [DllImport("advapi32.dll", CharSet = CharSet.Unicode, ExactSpelling = true, SetLastError = true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static extern ScmHandle OpenServiceW(ScmHandle manager, string name, uint access);
    [DllImport("advapi32.dll", ExactSpelling = true, SetLastError = true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool QueryServiceStatusEx(ScmHandle service, int level, out ServiceStatus status, uint size, out uint required);
    [DllImport("advapi32.dll", ExactSpelling = true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool CloseServiceHandle(IntPtr service);
    [DllImport("kernel32.dll", ExactSpelling = true, SetLastError = true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetNamedPipeServerProcessId(SafePipeHandle pipe, out uint pid);
    [DllImport("kernel32.dll", ExactSpelling = true, SetLastError = true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static extern SafeProcessHandle OpenProcess(uint access, [MarshalAs(UnmanagedType.Bool)] bool inherit, uint pid);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, ExactSpelling = true, SetLastError = true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool QueryFullProcessImageNameW(SafeProcessHandle process, uint flags, StringBuilder image, ref uint size);
    [DllImport("advapi32.dll", ExactSpelling = true, SetLastError = true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool OpenProcessToken(SafeProcessHandle process, uint access, out SafeAccessTokenHandle token);
    [DllImport("kernel32.dll", ExactSpelling = true, SetLastError = true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static extern uint WaitForSingleObject(SafeProcessHandle process, uint milliseconds);
}
