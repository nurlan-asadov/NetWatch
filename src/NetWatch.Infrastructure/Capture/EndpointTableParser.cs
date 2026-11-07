using System.Buffers.Binary;
using System.Net;
using NetWatch.Core.Capture;

namespace NetWatch.Infrastructure.Capture;

public enum EndpointTableKind { TcpV4, TcpV6, UdpV4, UdpV6 }

public static class EndpointTableParser
{
    public static IReadOnlyList<NetworkObservation> Parse(ReadOnlySpan<byte> table, EndpointTableKind kind, DateTimeOffset observedUtc)
    {
        var rowSize = kind switch
        {
            EndpointTableKind.TcpV4 => 24,
            EndpointTableKind.TcpV6 => 56,
            EndpointTableKind.UdpV4 => 12,
            EndpointTableKind.UdpV6 => 28,
            _ => throw new ArgumentOutOfRangeException(nameof(kind))
        };
        if (table.Length < 4) throw new InvalidDataException("Endpoint table header is truncated.");
        var count = BinaryPrimitives.ReadUInt32LittleEndian(table);
        if (count > 100_000 || count > (table.Length - 4) / rowSize)
            throw new InvalidDataException("Endpoint table exceeds its buffer or row limit.");
        var result = new List<NetworkObservation>((int)count);
        var tcp = kind is EndpointTableKind.TcpV4 or EndpointTableKind.TcpV6;
        var v6 = kind is EndpointTableKind.TcpV6 or EndpointTableKind.UdpV6;
        for (var index = 0; index < count; index++)
        {
            var row = table.Slice(4 + index * rowSize, rowSize);
            var localOffset = tcp && !v6 ? 4 : 0;
            var localPortOffset = v6 ? 20 : tcp ? 8 : 4;
            var nativePid = BinaryPrimitives.ReadUInt32LittleEndian(row[^4..]);
            if (nativePid > int.MaxValue) throw new InvalidDataException("Endpoint PID cannot be represented.");
            var nativeState = tcp ? BinaryPrimitives.ReadUInt32LittleEndian(row.Slice(v6 ? 48 : 0, 4)) : 0;
            var state = !tcp ? NetworkState.UdpEndpoint : nativeState is >= 1 and <= 12 ? (NetworkState)nativeState : NetworkState.Unknown;
            var local = v6 ? new IPAddress(row[..16], BinaryPrimitives.ReadUInt32BigEndian(row.Slice(16, 4)))
                : new IPAddress(row.Slice(localOffset, 4));
            IPAddress? remote = null;
            int? remotePort = null;
            if (tcp && state != NetworkState.Listen)
            {
                remote = v6 ? new IPAddress(row.Slice(24, 16), BinaryPrimitives.ReadUInt32BigEndian(row.Slice(40, 4)))
                    : new IPAddress(row.Slice(12, 4));
                remotePort = BinaryPrimitives.ReadUInt16BigEndian(row.Slice(v6 ? 44 : 16, 2));
            }
            // A PID from this table alone cannot establish a process lifetime.
            // ETW/lifetime reconciliation must supply ProcessKey, never guess it.
            result.Add(new NetworkObservation(Guid.NewGuid(), null, (int)nativePid, local,
                BinaryPrimitives.ReadUInt16BigEndian(row.Slice(localPortOffset, 2)), remote, remotePort,
                tcp ? TransportProtocol.Tcp : TransportProtocol.Udp, state, ObservationSource.Snapshot, observedUtc));
        }
        return result.AsReadOnly();
    }
}
