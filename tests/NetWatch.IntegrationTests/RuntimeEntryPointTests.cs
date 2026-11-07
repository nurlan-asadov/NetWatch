using System.Text.Json;
using NetWatch.TestSupport;
using Xunit;

namespace NetWatch.IntegrationTests;

public sealed class RuntimeEntryPointTests
{
    [Fact]
    public async Task RuntimeProbe_RendersWpfAndOpensSqlite()
    {
        var result = await FeasibilityApp.RunAsync("--probe-runtime");
        Assert.Equal(0, result.ExitCode);
        Assert.Empty(result.Error);
        using var document = JsonDocument.Parse(result.Output);
        var report = document.RootElement;
        Assert.Equal("RuntimeProbe", report.GetProperty("Role").GetString());
        Assert.False(report.GetProperty("IsElevated").GetBoolean());
        Assert.True(report.GetProperty("Is64Bit").GetBoolean());
        Assert.Equal(1, report.GetProperty("WpfRenderedWidth").GetInt32());
        Assert.Equal("000000FF", report.GetProperty("WpfPixelBgra").GetString());
        Assert.Matches(@"^\d+\.\d+\.\d+$", report.GetProperty("SqliteVersion").GetString()!);
        Assert.Contains(report.GetProperty("NativeModules").EnumerateArray(), module =>
            module.GetProperty("Name").GetString()!.Contains("sqlite", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(report.GetProperty("NativeModules").EnumerateArray(), module =>
            module.GetProperty("Name").GetString()!.Contains("wpfgfx", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task Status_DoesNotClaimWorkingCollector()
    {
        var result = await FeasibilityApp.RunAsync("--status");
        Assert.Equal(0, result.ExitCode);
        using var document = JsonDocument.Parse(result.Output);
        Assert.Equal("NotImplemented", document.RootElement.GetProperty("Collection").GetString());
        Assert.Equal("NotProbed", document.RootElement.GetProperty("Service").GetString());
        Assert.Equal("NotVerified", document.RootElement.GetProperty("PrivilegedStartup").GetString());
    }
}
