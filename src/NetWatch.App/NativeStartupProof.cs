using System.Runtime.InteropServices;

namespace NetWatch.App;

internal static class NativeStartupProof
{
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate int Verified();
    public static bool IsVerified()
    {
        var module = GetModuleHandleW(null);
        if (module == IntPtr.Zero) return false;
        var entry = GetProcAddress(module, "NetWatchNativeStartupVerified");
        return entry != IntPtr.Zero && Marshal.GetDelegateForFunctionPointer<Verified>(entry)() == 1;
    }
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static extern IntPtr GetModuleHandleW(string? name);
    [DllImport("kernel32.dll", CharSet = CharSet.Ansi, ExactSpelling = true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static extern IntPtr GetProcAddress(IntPtr module, string name);
}
