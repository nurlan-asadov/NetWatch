namespace NetWatch.Contracts.Ipc;

// Local display contracts only. Never pass these records to provider transport.
public sealed record QueryRequest(ProtocolEnvelope Envelope, long AfterSequence = 0, int PageSize = 100, string? Search = null);
public sealed record LocalConnectionRow(Guid Id, DateTimeOffset TimeUtc, int Pid, long? CreationFileTime,
    string Process, string? RemoteIp, int? RemotePort, string? Domain, string Provider, string Risk,
    string Protocol, string State, string Source);
public sealed record ComponentHealth(string Name, string State, string Detail);
public sealed record ActivityBucket(DateTimeOffset StartUtc, int Observations);
public sealed record OverviewData(int? ActiveConnections, int? UniqueExternalIps, int? ThreatAlerts,
    IReadOnlyList<ActivityBucket> Activity, IReadOnlyList<ComponentHealth> Health, IReadOnlyList<LocalConnectionRow> Recent);
public sealed record QueryReply(Guid RequestId, long Sequence, string Status, Guid Epoch, long Watermark,
    OverviewData? Overview = null, IReadOnlyList<LocalConnectionRow>? Rows = null);

public interface ILocalQueryHandler
{
    Task<QueryReply> HandleAsync(QueryRequest request, CancellationToken cancellationToken);
}
