using NetWatch.Core.Processes;
using Microsoft.Win32.SafeHandles;
using System.Runtime.InteropServices;

namespace NetWatch.Infrastructure.Capture;

public sealed record ProcessIdentityEvidence(ProcessKey Key, string? ImagePath, DateTimeOffset VerifiedUtc);

public sealed class WindowsProcessIdentity(TimeProvider clock)
{
    private readonly TimeProvider _clock = clock ?? throw new ArgumentNullException(nameof(clock));
    public ProcessIdentityEvidence? Read(int pid, DateTimeOffset observedUtc)
    {
        if (!OperatingSystem.IsWindows()) throw new PlatformNotSupportedException();
        var verifiedUtc = _clock.GetUtcNow();
        if (pid <= 0 || observedUtc < DateTimeOffset.UnixEpoch || observedUtc > verifiedUtc) return null;
        // Query only + synchronization, no memory read, mutation or debug privilege.
        using var process = OpenProcess(0x00101000, false, (uint)pid);
        if (process.IsInvalid || !GetProcessTimes(process, out var created, out _, out _, out _) ||
            created <= 0 || created > observedUtc.ToFileTime()) return null;
        string? image = null;
        var buffer = new char[512];
        uint length = (uint)buffer.Length;
        if (QueryFullProcessImageNameW(process, 0, buffer, ref length)) image = new string(buffer, 0, checked((int)length));
        else if (Marshal.GetLastPInvokeError() == 122)
        {
            buffer = new char[32768];
            length = (uint)buffer.Length;
            if (QueryFullProcessImageNameW(process, 0, buffer, ref length)) image = new string(buffer, 0, checked((int)length));
        }
        // A signaled/failed handle cannot prove the process remained alive from
        // the observation through this read. Never attach a later PID lifetime.
        if (WaitForSingleObject(process, 0) != 258) return null;
        return new(new ProcessKey(pid, created), image, verifiedUtc);
    }

    [DllImport("kernel32.dll", ExactSpelling = true, SetLastError = true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static extern SafeProcessHandle OpenProcess(uint access, [MarshalAs(UnmanagedType.Bool)] bool inherit, uint pid);

    [DllImport("kernel32.dll", ExactSpelling = true, SetLastError = true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetProcessTimes(SafeProcessHandle process, out long creation, out long exit, out long kernel, out long user);

    [DllImport("kernel32.dll", ExactSpelling = true, CharSet = CharSet.Unicode, SetLastError = true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool QueryFullProcessImageNameW(SafeProcessHandle process, uint flags, [Out] char[] image, ref uint length);

    [DllImport("kernel32.dll", ExactSpelling = true, SetLastError = true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static extern uint WaitForSingleObject(SafeProcessHandle process, uint milliseconds);
}
