using System.Net;
using NetWatch.Core.Processes;

namespace NetWatch.Core.Capture;

public enum TransportProtocol { Tcp = 6, Udp = 17 }
public enum ObservationSource { Snapshot = 1, Etw = 2 }
public enum NetworkState { Unknown, Closed, Listen, SynSent, SynReceived, Established, FinWait1, FinWait2, CloseWait, Closing, LastAck, TimeWait, DeleteTcb, UdpEndpoint, Observed }

public sealed class NetworkObservation
{
    private readonly IPAddress _local;
    private readonly IPAddress? _remote;

    public NetworkObservation(Guid id, ProcessKey? process, int observedPid, IPAddress localAddress,
        int localPort, IPAddress? remoteAddress, int? remotePort, TransportProtocol protocol,
        NetworkState state, ObservationSource source, DateTimeOffset observedUtc)
    {
        if (id == Guid.Empty) throw new ArgumentException("An observation needs a stable identity.", nameof(id));
        ArgumentNullException.ThrowIfNull(localAddress);
        ArgumentOutOfRangeException.ThrowIfNegative(observedPid);
        if (process is not null && process.Pid != observedPid)
            throw new ArgumentException("Process lifetime does not match the observed PID.", nameof(process));
        if ((uint)localPort > 65535) throw new ArgumentOutOfRangeException(nameof(localPort));
        if (remotePort is < 0 or > 65535) throw new ArgumentOutOfRangeException(nameof(remotePort));
        if ((remoteAddress is null) != (remotePort is null))
            throw new ArgumentException("Remote address and port must both be present or absent.");
        if (!Enum.IsDefined(protocol)) throw new ArgumentOutOfRangeException(nameof(protocol));
        if (!Enum.IsDefined(state)) throw new ArgumentOutOfRangeException(nameof(state));
        if (!Enum.IsDefined(source)) throw new ArgumentOutOfRangeException(nameof(source));
        if (observedUtc < DateTimeOffset.UnixEpoch) throw new ArgumentOutOfRangeException(nameof(observedUtc));
        _local = Clone(localAddress.IsIPv4MappedToIPv6 ? localAddress.MapToIPv4() : localAddress);
        _remote = remoteAddress is null ? null : Clone(remoteAddress.IsIPv4MappedToIPv6 ? remoteAddress.MapToIPv4() : remoteAddress);
        if (_remote is not null && _local.AddressFamily != _remote.AddressFamily)
            throw new ArgumentException("Endpoint address families must match.");
        Id = id;
        Process = process;
        ObservedPid = observedPid;
        LocalPort = localPort;
        RemotePort = remotePort;
        Protocol = protocol;
        State = state;
        Source = source;
        ObservedUtc = observedUtc.ToUniversalTime();
    }

    public Guid Id { get; }
    public ProcessKey? Process { get; }
    public int ObservedPid { get; }
    public IPAddress LocalAddress => Clone(_local);
    public int LocalPort { get; }
    public IPAddress? RemoteAddress => _remote is null ? null : Clone(_remote);
    public int? RemotePort { get; }
    public TransportProtocol Protocol { get; }
    public NetworkState State { get; }
    public ObservationSource Source { get; }
    public DateTimeOffset ObservedUtc { get; }

    private static IPAddress Clone(IPAddress value) => value.AddressFamily == System.Net.Sockets.AddressFamily.InterNetworkV6
        ? new IPAddress(value.GetAddressBytes(), value.ScopeId) : new IPAddress(value.GetAddressBytes());
}
