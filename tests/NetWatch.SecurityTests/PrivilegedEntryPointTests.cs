using NetWatch.TestSupport;
using Xunit;

namespace NetWatch.SecurityTests;

public sealed class PrivilegedEntryPointTests
{
    [Fact]
    public async Task Launcher_RejectsElevatedContextBeforeStartingArtifact()
        => await Assert.ThrowsAsync<InvalidOperationException>(() =>
            FeasibilityApp.RunAsync("--status", simulateElevatedContext: true));

    [Theory]
    [InlineData("--service")]
    [InlineData("--install")]
    [InlineData("--uninstall")]
    [InlineData("--upgrade")]
    [InlineData("--repair")]
    public async Task UnverifiedPrivilegedRole_IsRefused(string role)
    {
        var result = await FeasibilityApp.RunAsync(role);
        Assert.Equal(78, result.ExitCode);
        Assert.Empty(result.Output);
        Assert.Contains("Privileged execution is disabled", result.Error, StringComparison.Ordinal);
    }

    [Fact]
    public async Task UnsupportedRole_IsRejectedWithoutEchoingInput()
    {
        var result = await FeasibilityApp.RunAsync("--invalid-sensitive-value");
        Assert.Equal(64, result.ExitCode);
        Assert.DoesNotContain("sensitive-value", result.Error, StringComparison.Ordinal);
    }
}
