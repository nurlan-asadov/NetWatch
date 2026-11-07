using System.Diagnostics;
using System.Security.Principal;

namespace NetWatch.TestSupport;

internal sealed record AppResult(int ExitCode, string Output, string Error);

internal static class FeasibilityApp
{
    public static async Task<AppResult> RunAsync(string role, bool simulateElevatedContext = false)
    {
        using var identity = WindowsIdentity.GetCurrent();
        var elevated = new WindowsPrincipal(identity).IsInRole(WindowsBuiltInRole.Administrator);
        // Test simulation can only tighten the check; it cannot bypass the real token.
        // Reject BEFORE Process.Start: the app's own managed guard would be too late.
        if (elevated || simulateElevatedContext)
            throw new InvalidOperationException("Do not launch the unverified artifact from an elevated test context.");

        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (root is not null && !File.Exists(Path.Combine(root.FullName, "NetWatch.slnx")))
            root = root.Parent;
        if (root is null) throw new InvalidOperationException("Repository root is unavailable.");
        var configuration = new DirectoryInfo(AppContext.BaseDirectory).Parent!.Name;
        var executable = Path.Combine(root.FullName, "src", "NetWatch.App", "bin", configuration,
            "net10.0-windows", "win-x64", "NetWatch.exe");
        if (!File.Exists(executable)) throw new FileNotFoundException("Build the referenced feasibility app first.", executable);
        var start = new ProcessStartInfo(executable)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            WorkingDirectory = root.FullName
        };
        start.ArgumentList.Add(role);
        start.Environment["DOTNET_ROOT"] = Path.Combine(root.FullName, ".dotnet");
        start.Environment["DOTNET_CLI_TELEMETRY_OPTOUT"] = "1";
        using var process = Process.Start(start) ?? throw new InvalidOperationException("Cannot start owned probe.");
        var output = process.StandardOutput.ReadToEndAsync();
        var error = process.StandardError.ReadToEndAsync();
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        try
        {
            await process.WaitForExitAsync(timeout.Token);
            return new AppResult(process.ExitCode, await output, await error);
        }
        finally
        {
            if (!process.HasExited)
            {
                process.Kill(entireProcessTree: true);
                await process.WaitForExitAsync();
            }
        }
    }
}
