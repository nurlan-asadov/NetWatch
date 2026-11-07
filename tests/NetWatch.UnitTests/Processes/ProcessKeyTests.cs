using NetWatch.Core.Processes;
using Xunit;

namespace NetWatch.UnitTests.Processes;

public sealed class ProcessKeyTests
{
    [Fact]
    public void MissingIdentity_IsNullRatherThanAFakeZeroPidLifetime()
    {
        object? missing = default(ProcessKey);
        Assert.Null(missing);
    }

    [Fact]
    public void NativeIdentityValues_ArePreserved()
    {
        var key = new ProcessKey(42, 133000000000000001);
        Assert.Equal(42, key.Pid);
        Assert.Equal(133000000000000001, key.CreationTimeFileTimeUtc);
    }

    [Fact]
    public void ReusedPid_IsNotTheSameProcess()
        => Assert.NotEqual(new ProcessKey(42, 133000000000000001), new ProcessKey(42, 133000000000000002));

    [Fact]
    public void SamePidAndCreationTime_IsSameLifetime()
        => Assert.Equal(new ProcessKey(42, 133000000000000001), new ProcessKey(42, 133000000000000001));

    [Fact]
    public void DifferentPids_AreDifferentProcesses()
        => Assert.NotEqual(new ProcessKey(42, 133000000000000001), new ProcessKey(43, 133000000000000001));

    [Theory]
    [InlineData(0, 133000000000000001)]
    [InlineData(-1, 133000000000000001)]
    [InlineData(42, 0)]
    [InlineData(42, -1)]
    public void MissingOrInvalidIdentity_IsRejected(int pid, long time)
        => Assert.Throws<ArgumentOutOfRangeException>(() => new ProcessKey(pid, time));
}
