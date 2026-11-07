using System.Buffers.Binary;
using System.Net;
using System.Net.Sockets;
using NetWatch.Core.Capture;
using NetWatch.Infrastructure.Capture;
using Xunit;

namespace NetWatch.IntegrationTests.Capture;

public sealed class EndpointTableTests
{
    private static readonly DateTimeOffset Time = new(2026, 11, 7, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void TcpV4_ParsesNetworkPortsAndNativePidWithoutInventingLifetime()
    {
        byte[] table = [1, 0, 0, 0, 5, 0, 0, 0, 192, 0, 2, 10, 0xC0, 0, 0, 0,
            198, 51, 100, 20, 1, 0xBB, 0, 0, 42, 0, 0, 0];
        var item = Assert.Single(EndpointTableParser.Parse(table, EndpointTableKind.TcpV4, Time));
        Assert.Equal("192.0.2.10", item.LocalAddress.ToString());
        Assert.Equal(49152, item.LocalPort);
        Assert.Equal("198.51.100.20", item.RemoteAddress!.ToString());
        Assert.Equal(443, item.RemotePort);
        Assert.Equal(42, item.ObservedPid);
        Assert.Null(item.Process);
        Assert.Equal(NetworkState.Established, item.State);
        Assert.Equal(ObservationSource.Snapshot, item.Source);
        Assert.Equal(Time, item.ObservedUtc);
    }

    [Fact]
    public void UdpV6_PreservesScopeAndNeverInventsRemotePeer()
    {
        var table = new byte[32];
        table[0] = 1;
        IPAddress.Parse("fe80::1234").GetAddressBytes().CopyTo(table, 4);
        BinaryPrimitives.WriteUInt32BigEndian(table.AsSpan(20), 7);
        BinaryPrimitives.WriteUInt16BigEndian(table.AsSpan(24), 5353);
        BinaryPrimitives.WriteInt32LittleEndian(table.AsSpan(28), 81);
        var item = Assert.Single(EndpointTableParser.Parse(table, EndpointTableKind.UdpV6, Time));
        Assert.Equal("fe80::1234%7", item.LocalAddress.ToString());
        Assert.Equal(5353, item.LocalPort);
        Assert.Equal(81, item.ObservedPid);
        Assert.Equal(TransportProtocol.Udp, item.Protocol);
        Assert.Equal(NetworkState.UdpEndpoint, item.State);
        Assert.Null(item.RemoteAddress);
        Assert.Null(item.RemotePort);
    }

    [Fact]
    public void TcpV6_ListenerIgnoresUndefinedRemoteFields()
    {
        var table = new byte[60];
        table[0] = 1;
        IPAddress.IPv6Loopback.GetAddressBytes().CopyTo(table, 4);
        BinaryPrimitives.WriteUInt16BigEndian(table.AsSpan(24), 8080);
        table.AsSpan(28, 16).Fill(255);
        BinaryPrimitives.WriteInt32LittleEndian(table.AsSpan(52), 2);
        BinaryPrimitives.WriteInt32LittleEndian(table.AsSpan(56), 123);
        var item = Assert.Single(EndpointTableParser.Parse(table, EndpointTableKind.TcpV6, Time));
        Assert.Equal("::1", item.LocalAddress.ToString());
        Assert.Equal(8080, item.LocalPort);
        Assert.Equal(NetworkState.Listen, item.State);
        Assert.Equal(123, item.ObservedPid);
        Assert.Null(item.RemoteAddress);
        Assert.Null(item.RemotePort);
    }

    [Fact]
    public void UdpV4_ParsesLocalEndpointOnly()
    {
        byte[] table = [1, 0, 0, 0, 192, 0, 2, 1, 0x14, 0xE9, 0, 0, 11, 0, 0, 0];
        var item = Assert.Single(EndpointTableParser.Parse(table, EndpointTableKind.UdpV4, Time));
        Assert.Equal(5353, item.LocalPort);
        Assert.Equal("192.0.2.1", item.LocalAddress.ToString());
        Assert.Equal(11, item.ObservedPid);
        Assert.Null(item.RemoteAddress);
    }

    [Fact]
    public void EmptyTable_IsEmptyRatherThanFailure() => Assert.Empty(EndpointTableParser.Parse([0, 0, 0, 0], EndpointTableKind.TcpV4, Time));

    [Theory]
    [InlineData(0)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(27)]
    public void TruncatedRowsOrHeader_AreRejected(int length)
    {
        var table = new byte[length];
        if (length > 0) table[0] = 1;
        Assert.Throws<InvalidDataException>(() => EndpointTableParser.Parse(table, EndpointTableKind.TcpV4, Time));
    }

    [Fact]
    public void HostileCount_IsRejectedBeforeAllocatingRows() => Assert.Throws<InvalidDataException>(() =>
        EndpointTableParser.Parse([255, 255, 255, 255], EndpointTableKind.TcpV6, Time));

    [Fact]
    public void RealWindowsSnapshots_FindOnlyTestOwnedTcpAndUdpFacts()
    {
        // Synthetic loopback endpoints only. No traffic leaves the machine and
        // assertions never include unrelated machine connections in failures.
        using var tcp = new TcpListener(IPAddress.Loopback, 0);
        tcp.Start();
        using var udp = new UdpClient(new IPEndPoint(IPAddress.Loopback, 0));
        var tcpPort = ((IPEndPoint)tcp.LocalEndpoint).Port;
        var udpPort = ((IPEndPoint)udp.Client.LocalEndPoint!).Port;
        var snapshot = new WindowsEndpointSnapshot(TimeProvider.System).Capture();
        Assert.Contains(true, snapshot.Select(item => item.ObservedPid == Environment.ProcessId && item.LocalPort == tcpPort
            && item.Protocol == TransportProtocol.Tcp && item.State == NetworkState.Listen));
        Assert.Contains(true, snapshot.Select(item => item.ObservedPid == Environment.ProcessId && item.LocalPort == udpPort
            && item.Protocol == TransportProtocol.Udp && item.RemoteAddress is null));
    }
}
