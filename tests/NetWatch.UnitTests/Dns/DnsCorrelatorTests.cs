using System.Net;
using NetWatch.Core.Capture;
using NetWatch.Core.Dns;
using NetWatch.Core.Processes;
using Xunit;

namespace NetWatch.UnitTests.Dns;

public sealed class DnsCorrelatorTests
{
    private static readonly DateTimeOffset Time = new(2026, 11, 7, 12, 0, 0, TimeSpan.Zero);
    private static readonly ProcessKey Process = new(42, 12345);

    [Fact]
    public void MatchingLifetimeAddressAndTime_IsProbableNotConfirmed()
    {
        var correlator = new DnsCorrelator(10, TimeSpan.FromMinutes(2));
        correlator.Observe(Dns("Synthetic.Invalid."));
        var result = correlator.Correlate(Connection());
        Assert.Equal(DnsConfidence.Probable, result.Confidence);
        Assert.Equal(["synthetic.invalid"], result.Domains);
        Assert.Equal("SameLifetimeAndAnswerWithinWindow", result.Reason);
    }

    [Fact]
    public void ReusedPid_DoesNotInheritEarlierLifetimeDns()
    {
        var correlator = new DnsCorrelator(10, TimeSpan.FromMinutes(2));
        correlator.Observe(Dns("old.invalid"));
        var result = correlator.Correlate(Connection(process: new ProcessKey(42, 99999)));
        Assert.Equal(DnsConfidence.Unknown, result.Confidence);
        Assert.Empty(result.Domains);
    }

    [Fact]
    public void TimingWithoutMatchingAnswer_DoesNotAttributeDomain()
    {
        var correlator = new DnsCorrelator(10, TimeSpan.FromMinutes(2));
        correlator.Observe(Dns("wrong.invalid", answer: "203.0.113.1"));
        Assert.Equal(DnsConfidence.Unknown, correlator.Correlate(Connection()).Confidence);
    }

    [Fact]
    public void SharedAddressForSameLifetime_RemainsAmbiguous()
    {
        var correlator = new DnsCorrelator(10, TimeSpan.FromMinutes(2));
        correlator.Observe(Dns("first.invalid"));
        correlator.Observe(Dns("second.invalid"));
        var result = correlator.Correlate(Connection());
        Assert.Equal(DnsConfidence.Uncertain, result.Confidence);
        Assert.Equal(["first.invalid", "second.invalid"], result.Domains);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(121)]
    public void FutureOrExpiredDns_DoesNotAttribute(int ageSeconds)
    {
        var correlator = new DnsCorrelator(10, TimeSpan.FromMinutes(2));
        correlator.Observe(Dns("outside.invalid", time: Time.AddSeconds(-ageSeconds)));
        Assert.Equal(DnsConfidence.Unknown, correlator.Correlate(Connection(time: Time)).Confidence);
    }

    [Fact]
    public void Capacity_EvictsOldestRatherThanGrowingIndefinitely()
    {
        var correlator = new DnsCorrelator(2, TimeSpan.FromMinutes(2));
        correlator.Observe(Dns("evicted.invalid"));
        correlator.Observe(Dns("other.invalid", answer: "203.0.113.1"));
        correlator.Observe(Dns("retained.invalid", answer: "203.0.113.2"));
        Assert.Equal(2, correlator.Count);
        Assert.Empty(correlator.Correlate(Connection()).Domains);
    }

    [Fact]
    public void UnknownDnsLifetime_DoesNotGuessFromIpAlone()
    {
        var correlator = new DnsCorrelator(2, TimeSpan.FromMinutes(2));
        correlator.Observe(new LocalDnsObservation(null, "unknown.invalid", 1, [IPAddress.Parse("198.51.100.1")], Time));
        Assert.Equal(DnsConfidence.Unknown, correlator.Correlate(Connection()).Confidence);
    }

    [Fact]
    public void InvalidDomainOrUnboundedAnswerSet_IsRejected()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => Dns(new string('x', 254)));
        Assert.Throws<ArgumentException>(() => Dns("invalid\nname"));
        Assert.Throws<ArgumentOutOfRangeException>(() => new LocalDnsObservation(Process, "synthetic.invalid", 1,
            Enumerable.Repeat(IPAddress.Loopback, 257), Time));
    }

    private static LocalDnsObservation Dns(string name, string answer = "198.51.100.1", DateTimeOffset? time = null) =>
        new(Process, name, 1, [IPAddress.Parse(answer)], time ?? Time);

    private static NetworkObservation Connection(ProcessKey? process = null, DateTimeOffset? time = null) =>
        new(Guid.NewGuid(), process ?? Process, 42, IPAddress.Parse("192.0.2.1"), 1234,
            IPAddress.Parse("198.51.100.1"), 443, TransportProtocol.Tcp, NetworkState.Established,
            ObservationSource.Etw, time ?? Time.AddSeconds(1));
}
