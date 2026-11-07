using System.Diagnostics;
using NetWatch.Infrastructure.Capture;
using Xunit;

namespace NetWatch.IntegrationTests.Capture;

public sealed class WindowsProcessIdentityTests
{
    [Fact]
    public void OwnProcess_UsesRealCreationFileTimeNotLookupTime()
    {
        using var current = Process.GetCurrentProcess();
        var observed = DateTimeOffset.UtcNow;
        var evidence = Assert.IsType<ProcessIdentityEvidence>(new WindowsProcessIdentity(TimeProvider.System).Read(Environment.ProcessId, observed));
        Assert.Equal(Environment.ProcessId, evidence.Key.Pid);
        Assert.Equal(current.StartTime.ToUniversalTime().ToFileTimeUtc(), evidence.Key.CreationTimeFileTimeUtc);
        Assert.True(evidence.Key.CreationTimeFileTimeUtc <= observed.ToFileTime());
        Assert.True(evidence.VerifiedUtc >= observed);
        // The test reads only its own executable, never unrelated process metadata.
        Assert.Equal(Environment.ProcessPath, evidence.ImagePath, ignoreCase: true);
    }

    [Fact]
    public void ObservationBeforeProcessCreation_CannotBeAttributedToReusedPid()
    {
        using var current = Process.GetCurrentProcess();
        var beforeCreation = new DateTimeOffset(current.StartTime.ToUniversalTime()).AddTicks(-1);
        Assert.Null(new WindowsProcessIdentity(TimeProvider.System).Read(Environment.ProcessId, beforeCreation));
    }

    [Fact]
    public void FutureObservation_CannotEstablishLifetimeEvidence()
    {
        Assert.Null(new WindowsProcessIdentity(TimeProvider.System).Read(Environment.ProcessId, DateTimeOffset.UtcNow.AddDays(1)));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(int.MaxValue)]
    public void InvalidOrMissingProcess_RemainsUnknown(int pid) =>
        Assert.Null(new WindowsProcessIdentity(TimeProvider.System).Read(pid, DateTimeOffset.UtcNow));
}
