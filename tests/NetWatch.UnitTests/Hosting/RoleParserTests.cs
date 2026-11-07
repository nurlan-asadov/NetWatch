using NetWatch.Contracts.Hosting;
using Xunit;

namespace NetWatch.UnitTests.Hosting;

public sealed class RoleParserTests
{
    [Fact]
    public void NoArguments_StartDesktop() => Assert.Equal(LaunchRole.Desktop, LaunchOptions.Parse([]));

    [Theory]
    [InlineData("--background", LaunchRole.Background)]
    [InlineData("--service", LaunchRole.Service)]
    [InlineData("--install", LaunchRole.Install)]
    [InlineData("--uninstall", LaunchRole.Uninstall)]
    [InlineData("--upgrade", LaunchRole.Upgrade)]
    [InlineData("--repair", LaunchRole.Repair)]
    [InlineData("--status", LaunchRole.Status)]
    [InlineData("--probe-runtime", LaunchRole.RuntimeProbe)]
    public void KnownFlag_SelectsOnlyItsRole(string flag, LaunchRole expected)
        => Assert.Equal(expected, LaunchOptions.Parse([flag]));

    [Fact]
    public void CombinedRoles_AreRejected()
        => Assert.Throws<ArgumentException>(() => LaunchOptions.Parse(["--service", "--install"]));

    [Theory]
    [InlineData("--unknown")]
    [InlineData("--Service")]
    [InlineData("")]
    public void UnsupportedFlag_IsRejected(string flag)
        => Assert.Throws<ArgumentException>(() => LaunchOptions.Parse([flag]));

    [Fact]
    public void NullArguments_AreRejected()
        => Assert.Throws<ArgumentNullException>(() => LaunchOptions.Parse(null!));
}
