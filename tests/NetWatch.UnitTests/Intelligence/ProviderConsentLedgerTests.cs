using NetWatch.Core.Intelligence;
using Xunit;

namespace NetWatch.UnitTests.Intelligence;

public sealed class ProviderConsentLedgerTests
{
    [Fact]
    public void ThrowingCancellationCallback_DoesNotLeaveOtherProviderLeasesActive()
    {
        var ledger = new ProviderConsentLedger();
        var leases = new List<ProviderConsentLease>();
        foreach (var provider in Enum.GetValues<ReputationProvider>())
        {
            ledger.Set(provider, true, 0);
            Assert.True(ledger.TryAcquire(provider, 1, out var lease));
            leases.Add(lease);
        }
        using var registration = leases[0].CancellationToken.Register(() => throw new InvalidOperationException("Synthetic callback failure"));
        Assert.Throws<AggregateException>(() => ledger.Dispose());
        Assert.All(leases, lease => Assert.True(lease.CancellationToken.IsCancellationRequested));
    }

    [Fact]
    public void RestoredConsent_UsesDurableRevisionAndStillRevokesLeases()
    {
        using var consent = new ProviderConsentLedger([
            new(ReputationProvider.Otx, 7, true), new(ReputationProvider.VirusTotal, 4, false),
            new(ReputationProvider.AbuseIpDb, 0, false)]);
        Assert.True(consent.TryAcquire(ReputationProvider.Otx, 7, out var lease));
        Assert.False(consent.TryAcquire(ReputationProvider.Otx, 0, out _));
        Assert.False(consent.TryAcquire(ReputationProvider.VirusTotal, 4, out _));
        consent.Set(ReputationProvider.Otx, false, 7);
        Assert.True(lease.CancellationToken.IsCancellationRequested);
    }

    [Fact]
    public void InvalidRestoredConsent_CannotBeAccepted()
    {
        Assert.Throws<ArgumentException>(() => new ProviderConsentLedger([new(ReputationProvider.Otx, 1, true)]));
        Assert.Throws<ArgumentException>(() => new ProviderConsentLedger([
            new(ReputationProvider.Otx, 1, true), new(ReputationProvider.Otx, 2, true), new(ReputationProvider.VirusTotal, 0, false)]));
        Assert.Throws<ArgumentException>(() => new ProviderConsentLedger([
            new(ReputationProvider.Otx, -1, true), new(ReputationProvider.AbuseIpDb, 0, false), new(ReputationProvider.VirusTotal, 0, false)]));
    }

    [Fact]
    public void DefaultConsent_DoesNotPermitDispatch()
    {
        using var consent = new ProviderConsentLedger();
        Assert.Equal(0, consent.Revision(ReputationProvider.VirusTotal));
        Assert.False(consent.TryAcquire(ReputationProvider.VirusTotal, 0, out var lease));
        Assert.Null(lease);
    }

    [Fact]
    public void Revocation_CancelsActiveLeaseAndRejectsStaleQueuedRevision()
    {
        using var consent = new ProviderConsentLedger();
        Assert.Equal(1, consent.Set(ReputationProvider.VirusTotal, true, 0));
        Assert.True(consent.TryAcquire(ReputationProvider.VirusTotal, 1, out var lease));
        Assert.Equal(ReputationProvider.VirusTotal, lease.Provider);
        Assert.False(lease.CancellationToken.IsCancellationRequested);
        Assert.Equal(2, consent.Set(ReputationProvider.VirusTotal, false, 1));
        Assert.True(lease.CancellationToken.IsCancellationRequested);
        Assert.False(consent.TryAcquire(ReputationProvider.VirusTotal, 1, out _));
        Assert.Equal(3, consent.Set(ReputationProvider.VirusTotal, true, 2));
        Assert.False(consent.TryAcquire(ReputationProvider.VirusTotal, 1, out _));
        Assert.True(consent.TryAcquire(ReputationProvider.VirusTotal, 3, out var fresh));
        Assert.False(fresh.CancellationToken.IsCancellationRequested);
    }

    [Fact]
    public void Providers_HaveIndependentConsentAndStaleChangesDoNotApply()
    {
        using var consent = new ProviderConsentLedger();
        consent.Set(ReputationProvider.AbuseIpDb, true, 0);
        Assert.False(consent.TryAcquire(ReputationProvider.Otx, 0, out _));
        Assert.Throws<InvalidOperationException>(() => consent.Set(ReputationProvider.AbuseIpDb, false, 0));
        Assert.True(consent.TryAcquire(ReputationProvider.AbuseIpDb, 1, out _));
    }

    [Fact]
    public void Disposal_CancelsLeasesAndRejectsNewAcquisition()
    {
        var consent = new ProviderConsentLedger();
        consent.Set(ReputationProvider.Otx, true, 0);
        Assert.True(consent.TryAcquire(ReputationProvider.Otx, 1, out var lease));
        consent.Dispose();
        Assert.True(lease.CancellationToken.IsCancellationRequested);
        Assert.Throws<ObjectDisposedException>(() => consent.TryAcquire(ReputationProvider.Otx, 1, out _));
    }
}
