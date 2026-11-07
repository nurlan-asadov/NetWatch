using System.Net;
using NetWatch.Contracts.Ipc;
using NetWatch.Core.Capture;
using NetWatch.Infrastructure.History;
using NetWatch.Service;
using Xunit;

namespace NetWatch.IntegrationTests.Capture;

public sealed class CollectionRuntimeTests
{
    [Fact]
    public async Task SuccessfulSnapshot_IsPersistedAndSuppliesTruthfulOverviewAndHistory()
    {
        var path = Path.Combine(Path.GetTempPath(), "NetWatch-runtime-" + Guid.NewGuid().ToString("N") + ".db");
        try
        {
            await using var store = new HistoryStore(path);
            await store.InitializeAsync(TestContext.Current.CancellationToken);
            var now = DateTimeOffset.UtcNow;
            NetworkObservation[] observations = [Item("8.8.8.8", NetworkState.Established, now),
                Item("192.168.1.20", NetworkState.Established, now), Item(null, NetworkState.UdpEndpoint, now),
                Item("1.1.1.1", NetworkState.TimeWait, now)];
            var runtime = new CollectionRuntime(store, () => observations, (_, _) => null, TimeProvider.System);
            await runtime.CaptureOnceAsync(TestContext.Current.CancellationToken);
            var reply = await runtime.HandleAsync(Request(PipeOperation.Overview), TestContext.Current.CancellationToken);
            var overview = Assert.IsType<OverviewData>(reply.Overview);
            Assert.Equal(2, overview.ActiveConnections); // Established TCP, not UDP listeners or TIME_WAIT.
            Assert.Equal(1, overview.UniqueExternalIps); // Current established public peers only.
            Assert.Null(overview.ThreatAlerts); // No intelligence analysis has run.
            Assert.Equal(4, overview.Recent.Count);
            Assert.All(overview.Recent, row => { Assert.Equal("Unknown", row.Risk); Assert.Null(row.CreationFileTime); Assert.Null(row.Domain); });
            Assert.Contains(overview.Health, item => item.Name == "Network Monitoring" && item.State == "Degraded"); // ETW not enabled yet.
            var history = await runtime.HandleAsync(Request(PipeOperation.History), TestContext.Current.CancellationToken);
            Assert.Equal(4, Assert.IsAssignableFrom<IReadOnlyList<LocalConnectionRow>>(history.Rows).Count);
            Assert.NotEqual(Guid.Empty, history.Epoch);
            Assert.Equal(4, history.Watermark);
        }
        finally { DeleteDatabase(path); }
    }

    [Fact]
    public async Task FailedSnapshot_DoesNotKeepStaleKpisOrClaimHealthyCollection()
    {
        var path = Path.Combine(Path.GetTempPath(), "NetWatch-runtime-" + Guid.NewGuid().ToString("N") + ".db");
        try
        {
            await using var store = new HistoryStore(path);
            await store.InitializeAsync(TestContext.Current.CancellationToken);
            var failed = false;
            var runtime = new CollectionRuntime(store, () => failed ? throw new IOException("synthetic failure") :
                [Item("8.8.8.8", NetworkState.Established, DateTimeOffset.UtcNow)], (_, _) => null, TimeProvider.System);
            await runtime.CaptureOnceAsync(TestContext.Current.CancellationToken);
            failed = true;
            await runtime.CaptureOnceAsync(TestContext.Current.CancellationToken);
            var reply = await runtime.HandleAsync(Request(PipeOperation.Overview), TestContext.Current.CancellationToken);
            Assert.Null(reply.Overview!.ActiveConnections);
            Assert.Null(reply.Overview.UniqueExternalIps);
            Assert.Contains(reply.Overview.Health, item => item.Name == "Network Monitoring" && item.State == "Unavailable");
            Assert.Single(reply.Overview.Recent); // Historical evidence remains, not counted as live.
        }
        finally { DeleteDatabase(path); }
    }

    private static QueryRequest Request(PipeOperation operation) => new(new(1, Guid.NewGuid(), 1, operation));
    private static NetworkObservation Item(string? remote, NetworkState state, DateTimeOffset now) => new(Guid.NewGuid(), null,
        Environment.ProcessId, IPAddress.Parse("192.168.1.10"), 3456, remote is null ? null : IPAddress.Parse(remote),
        remote is null ? null : 443, state == NetworkState.UdpEndpoint ? TransportProtocol.Udp : TransportProtocol.Tcp, state, ObservationSource.Snapshot, now);
    private static void DeleteDatabase(string path)
    { foreach (var suffix in new[] { "", "-wal", "-shm" }) if (File.Exists(path + suffix)) File.Delete(path + suffix); }
}
