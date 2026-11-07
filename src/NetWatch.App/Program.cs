using System.Diagnostics;
using System.Security.Principal;
using System.Text.Json;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Data.Sqlite;
using NetWatch.Contracts.Hosting;
using NetWatch.App.Desktop;
using Brushes = System.Windows.Media.Brushes;

namespace NetWatch.App;

internal static class Program
{
    [STAThread]
    public static int Main(string[] args)
    {
        if (!OperatingSystem.IsWindowsVersionAtLeast(10, 0, 22000)) return 78;
        try
        {
            var role = LaunchOptions.Parse(args);
            using var identity = WindowsIdentity.GetCurrent();
            var elevated = new WindowsPrincipal(identity).IsInRole(WindowsBuiltInRole.Administrator);

            // Only the native executable can attest to checks BEFORE private runtime loading.
            if ((elevated && !NativeStartupProof.IsVerified()) || role is LaunchRole.Service or LaunchRole.Install or LaunchRole.Uninstall
                or LaunchRole.Upgrade or LaunchRole.Repair)
            {
                Console.Error.WriteLine("Privileged execution is disabled: protected pre-managed startup is not verified.");
                return 78;
            }

            if (role == LaunchRole.RuntimeProbe) return ProbeRuntime(elevated);
            if (elevated) return 78; // UI remains standard-token only; admin application roles not enabled yet.
            if (role == LaunchRole.Status)
            {
                Console.WriteLine(JsonSerializer.Serialize(new
                {
                    Phase = "ArchitectureAndFeasibility",
                    Collection = "NotImplemented",
                    Service = "NotProbed",
                    PrivilegedStartup = "NotVerified"
                }));
                return 0;
            }

            return DesktopHost.Run(role == LaunchRole.Background);
        }
        catch (ArgumentException)
        {
            Console.Error.WriteLine("Invalid arguments. Select one documented execution role.");
            return 64;
        }
        catch (Exception exception)
        {
            // Do not echo paths, captured data or whole exception/request bodies.
            Console.Error.WriteLine($"Feasibility probe failed ({exception.GetType().Name}).");
            return 70;
        }
    }

    private static int ProbeRuntime(bool elevated)
    {
        // Actual WPF rendering and in-memory SQLite exercise native dependency loading.
        // No capture session, provider request, persistent history, window or service is started.
        var visual = new DrawingVisual();
        using (var drawing = visual.RenderOpen())
            drawing.DrawRectangle(Brushes.Black, null, new Rect(0, 0, 1, 1));
        var bitmap = new RenderTargetBitmap(1, 1, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(visual);
        var pixels = new byte[4];
        bitmap.CopyPixels(pixels, 4, 0);

        using var connection = new SqliteConnection("Data Source=:memory:");
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT sqlite_version()";
        var sqliteVersion = (string)command.ExecuteScalar()!;

        using var process = Process.GetCurrentProcess();
        var modules = process.Modules.Cast<ProcessModule>()
            .Select(module => new { Name = module.ModuleName, Path = module.FileName })
            .Where(module => module.Name.Contains("coreclr", StringComparison.OrdinalIgnoreCase)
                || module.Name.Contains("sqlite", StringComparison.OrdinalIgnoreCase)
                || module.Name.Contains("wpfgfx", StringComparison.OrdinalIgnoreCase)
                || module.Name.Contains("PresentationNative", StringComparison.OrdinalIgnoreCase))
            .OrderBy(module => module.Name, StringComparer.OrdinalIgnoreCase)
            .ToArray();

        Console.WriteLine(JsonSerializer.Serialize(new
        {
            Role = "RuntimeProbe",
            IsElevated = elevated,
            Runtime = Environment.Version.ToString(),
            Is64Bit = Environment.Is64BitProcess,
            WpfRenderedWidth = bitmap.PixelWidth,
            WpfPixelBgra = Convert.ToHexString(pixels),
            SqliteVersion = sqliteVersion,
            NativeModules = modules
        }));
        return 0;
    }
}
