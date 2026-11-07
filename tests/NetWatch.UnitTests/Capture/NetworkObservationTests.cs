using System.Net;
using NetWatch.Core.Capture;
using NetWatch.Core.Processes;
using Xunit;

namespace NetWatch.UnitTests.Capture;

public sealed class NetworkObservationTests
{
    private static readonly DateTimeOffset Time = new(2026, 11, 7, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void NativeFacts_PreserveIdentityEndpointsSourceAndUtc()
    {
        var id = Guid.NewGuid();
        var item = new NetworkObservation(id, new ProcessKey(42, 12345), 42, IPAddress.Parse("192.0.2.10"),
            49152, IPAddress.Parse("198.51.100.1"), 443, TransportProtocol.Tcp,
            NetworkState.Established, ObservationSource.Snapshot, Time.ToOffset(TimeSpan.FromHours(4)));
        Assert.Equal(id, item.Id);
        Assert.Equal(new ProcessKey(42, 12345), item.Process);
        Assert.Equal(42, item.ObservedPid);
        Assert.Equal("192.0.2.10", item.LocalAddress.ToString());
        Assert.Equal(49152, item.LocalPort);
        Assert.Equal("198.51.100.1", item.RemoteAddress!.ToString());
        Assert.Equal(443, item.RemotePort);
        Assert.Equal(TransportProtocol.Tcp, item.Protocol);
        Assert.Equal(NetworkState.Established, item.State);
        Assert.Equal(ObservationSource.Snapshot, item.Source);
        Assert.Equal(Time, item.ObservedUtc);
        Assert.Equal(TimeSpan.Zero, item.ObservedUtc.Offset);
    }

    [Fact]
    public void UdpSnapshot_UnknownProcessAndPeerRemainUnknown()
    {
        var item = Create(local: IPAddress.IPv6Any, remote: null, remotePort: null, protocol: TransportProtocol.Udp);
        Assert.Null(item.Process);
        Assert.Null(item.RemoteAddress);
        Assert.Null(item.RemotePort);
        Assert.Equal("::", item.LocalAddress.ToString());
    }

    [Fact]
    public void AddressScopes_CannotBeMutatedThroughCallerOrGetter()
    {
        var address = IPAddress.Parse("fe80::1%3");
        var item = Create(local: address, remote: null, remotePort: null);
        address.ScopeId = 9;
        var copy = item.LocalAddress;
        copy.ScopeId = 12;
        Assert.Equal(3, item.LocalAddress.ScopeId);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(65536)]
    public void InvalidPort_IsRejected(int port) => Assert.Throws<ArgumentOutOfRangeException>(() => Create(localPort: port));

    [Fact]
    public void InconsistentProcessLifetime_IsRejected() => Assert.Throws<ArgumentException>(() => Create(process: new ProcessKey(99, 12345)));

    [Fact]
    public void IncompletePeer_IsRejected() => Assert.Throws<ArgumentException>(() => Create(remote: null, remotePort: 443));

    [Fact]
    public void MixedAddressFamilies_AreRejected() => Assert.Throws<ArgumentException>(() => Create(remote: IPAddress.IPv6Loopback));

    [Fact]
    public void UnknownProtocol_IsRejected() => Assert.Throws<ArgumentOutOfRangeException>(() => Create(protocol: (TransportProtocol)99));

    [Fact]
    public void EmptyId_IsRejected() => Assert.Throws<ArgumentException>(() => Create(id: Guid.Empty));

    [Fact]
    public void DefaultTime_IsRejected() => Assert.Throws<ArgumentOutOfRangeException>(() => Create(time: default(DateTimeOffset)));

    private static NetworkObservation Create(Guid? id = null, ProcessKey? process = null, IPAddress? local = null,
        int localPort = 1234, IPAddress? remote = null, int? remotePort = null,
        TransportProtocol protocol = TransportProtocol.Tcp, DateTimeOffset? time = null) =>
        new(id ?? Guid.NewGuid(), process, 42, local ?? IPAddress.Parse("192.0.2.1"), localPort,
            remote, remotePort, protocol, NetworkState.Observed, ObservationSource.Etw, time ?? Time);
}
