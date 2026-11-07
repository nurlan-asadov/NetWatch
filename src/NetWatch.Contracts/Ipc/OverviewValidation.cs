using System.IO;

namespace NetWatch.Contracts.Ipc;

public static class OverviewValidation
{
    public static void RequireValid(OverviewData snapshot)
    {
        if (snapshot is null || snapshot.ActiveConnections < 0 || snapshot.UniqueExternalIps < 0 || snapshot.ThreatAlerts < 0 ||
            snapshot.Recent is null || snapshot.Activity is null || snapshot.Health is null ||
            snapshot.Recent.Count > 500 || snapshot.Activity.Count > 120 || snapshot.Health.Count > 4)
            throw Invalid();
        foreach (var row in snapshot.Recent)
            if (row is null || row.Id == Guid.Empty || row.TimeUtc < DateTimeOffset.UnixEpoch || row.Pid < 0 || row.CreationFileTime is <= 0 ||
                row.RemotePort is < 0 or > 65535 || !Text(row.Process, 32768) || !Text(row.Provider, 256) || !Text(row.Risk, 64) ||
                !Text(row.Protocol, 16) || !Text(row.State, 64) || !Text(row.Source, 64) ||
                row.Domain is { Length: > 253 } || row.RemoteIp is { Length: > 64 }) throw Invalid();
        foreach (var health in snapshot.Health)
            if (health is null || !Text(health.Name, 64) || !Text(health.State, 32) || !Text(health.Detail, 1024)) throw Invalid();
        foreach (var bucket in snapshot.Activity)
            if (bucket is null || bucket.StartUtc < DateTimeOffset.UnixEpoch || bucket.Observations < 0) throw Invalid();
    }
    private static bool Text(string? value, int limit) => !string.IsNullOrEmpty(value) && value.Length <= limit && !value.Any(char.IsControl);
    private static InvalidDataException Invalid() => new("Local overview contains invalid or unbounded fields.");
}
