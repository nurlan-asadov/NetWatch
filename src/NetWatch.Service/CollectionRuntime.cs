using NetWatch.Contracts.Ipc;
using NetWatch.Infrastructure.Capture;
using NetWatch.Infrastructure.History;
using NetWatch.Core.Capture;
using NetWatch.Core.Intelligence;
using System.ComponentModel;
using Microsoft.Data.Sqlite;

namespace NetWatch.Service;

public sealed class CollectionRuntime : ILocalQueryHandler
{
    private readonly HistoryStore _store;
    private readonly Func<IReadOnlyList<NetworkObservation>> _capture;
    private readonly Func<int, DateTimeOffset, ProcessIdentityEvidence?> _identify;
    private readonly TimeProvider _clock;
    private readonly SemaphoreSlim _captureGate = new(1, 1);
    private readonly object _stateGate = new();
    private readonly Queue<LocalConnectionRow> _recent = new(500);
    private readonly Queue<ActivityBucket> _activity = new(120);
    private HashSet<string> _previous = new(StringComparer.Ordinal);
    private int? _active, _external;
    private string _captureState = "Unavailable", _storageState = "Unavailable";
    private int _identified, _total;

    public CollectionRuntime(HistoryStore store, Func<IReadOnlyList<NetworkObservation>> capture,
        Func<int, DateTimeOffset, ProcessIdentityEvidence?> identify, TimeProvider clock)
    {
        _store = store ?? throw new ArgumentNullException(nameof(store));
        _capture = capture ?? throw new ArgumentNullException(nameof(capture));
        _identify = identify ?? throw new ArgumentNullException(nameof(identify));
        _clock = clock ?? throw new ArgumentNullException(nameof(clock));
    }

    public async Task CaptureOnceAsync(CancellationToken cancellationToken)
    {
        await _captureGate.WaitAsync(cancellationToken);
        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            var captured = _capture().Take(20001).ToArray();
            if (captured.Length > 20000) throw new InvalidDataException("Endpoint snapshot exceeds its bounded processing capacity.");
            var identities = new Dictionary<int, ProcessIdentityEvidence?>();
            var observations = new List<NetworkObservation>(captured.Length);
            var names = new Dictionary<Guid, string>();
            var endpoints = new HashSet<string>(StringComparer.Ordinal);
            var publicPeers = new HashSet<string>(StringComparer.Ordinal);
            var active = 0;
            foreach (var item in captured)
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (!identities.TryGetValue(item.ObservedPid, out var identity))
                { identity = _identify(item.ObservedPid, item.ObservedUtc); identities.Add(item.ObservedPid, identity); }
                var observation = new NetworkObservation(item.Id, identity?.Key, item.ObservedPid, item.LocalAddress, item.LocalPort,
                    item.RemoteAddress, item.RemotePort, item.Protocol, item.State, item.Source, item.ObservedUtc);
                var key = $"{observation.ObservedPid}|{observation.Process?.CreationTimeFileTimeUtc}|{observation.Protocol}|{observation.LocalAddress}|{observation.LocalPort}|{observation.RemoteAddress}|{observation.RemotePort}|{observation.State}";
                endpoints.Add(key);
                if (!_previous.Contains(key))
                {
                    observations.Add(observation);
                    names[observation.Id] = identity?.ImagePath is { } image ? Path.GetFileName(image) : "Unknown";
                }
                if (observation.Protocol == TransportProtocol.Tcp && observation.State == NetworkState.Established)
                {
                    active++;
                    if (PublicIpIndicator.TryCreate(observation.RemoteAddress?.ToString(), out var indicator)) publicPeers.Add(indicator.Value);
                }
            }
            foreach (var batch in observations.Chunk(500)) await _store.AppendAsync(batch, cancellationToken);
            _previous = endpoints; // Advance reconciliation only after durable writes succeeded.
            lock (_stateGate)
            {
                _active = active; _external = publicPeers.Count; _captureState = "Degraded"; _storageState = "Healthy";
                _identified = identities.Count(pair => pair.Value is not null); _total = identities.Count;
                foreach (var item in observations)
                {
                    if (_recent.Count == 500) _recent.Dequeue();
                    _recent.Enqueue(Row(item, names[item.Id]));
                }
                if (_activity.Count == 120) _activity.Dequeue();
                _activity.Enqueue(new(_clock.GetUtcNow(), observations.Count));
            }
        }
        catch (Exception exception) when (exception is IOException or Win32Exception or SqliteException or UnauthorizedAccessException)
        {
            lock (_stateGate)
            {
                _active = _external = null; _captureState = "Unavailable";
                if (exception is SqliteException) _storageState = "Unavailable";
            }
        }
        finally { _captureGate.Release(); }
    }

    public async Task<QueryReply> HandleAsync(QueryRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        cancellationToken.ThrowIfCancellationRequested();
        if (request.PageSize is < 1 or > 500 || request.AfterSequence < 0 || request.Search is { Length: > 256 })
            throw new ArgumentException("Invalid bounded query.", nameof(request));
        var envelope = request.Envelope;
        var page = await _store.ReadAsync(request.AfterSequence, request.PageSize, cancellationToken);
        if (envelope.Operation == PipeOperation.History)
            return new(envelope.RequestId, envelope.Sequence, "Connected", page.Epoch, page.Watermark,
                Rows: page.Entries.Select(item => Row(item.Observation, "Unknown")).Where(item => Matches(item, request.Search)).ToArray());
        lock (_stateGate)
        {
            LocalConnectionRow[] recent = _recent.Reverse().Where(item => Matches(item, request.Search)).Take(request.PageSize).ToArray();
            var health = new ComponentHealth[] {
                new("Network Monitoring", _captureState, _captureState == "Unavailable" ? "Endpoint snapshots unavailable." : "TCP/UDP snapshots active; ETW coverage is not active."),
                new("Threat Intelligence", "Unavailable", "No provider worker is enabled; no results are inferred."),
                new("Process Tracking", _total > 0 && _identified == _total ? "Healthy" : "Degraded", "Lifetime identity is unavailable for some protected or exited processes."),
                new("Data Collection", _storageState, "Local WAL history; observed DNS and history never leave this device.") };
            var overview = new OverviewData(_active, _external, null, _activity.ToArray(), health, recent);
            return envelope.Operation switch
            {
                PipeOperation.Overview or PipeOperation.Status => new(envelope.RequestId, envelope.Sequence, "Connected", page.Epoch, page.Watermark, overview),
                PipeOperation.Connections => new(envelope.RequestId, envelope.Sequence, "Connected", page.Epoch, page.Watermark, Rows: recent),
                _ => new(envelope.RequestId, envelope.Sequence, "Unavailable", page.Epoch, page.Watermark)
            };
        }
    }

    private static bool Matches(LocalConnectionRow row, string? search) => string.IsNullOrEmpty(search) ||
        row.Process.Contains(search, StringComparison.OrdinalIgnoreCase) || row.RemoteIp?.Contains(search, StringComparison.OrdinalIgnoreCase) == true;
    private static LocalConnectionRow Row(NetworkObservation item, string process) => new(item.Id, item.ObservedUtc, item.ObservedPid,
        item.Process?.CreationTimeFileTimeUtc, process, item.RemoteAddress?.ToString(), item.RemotePort, null, "Unknown", "Unknown",
        item.Protocol.ToString(), item.State.ToString(), item.Source.ToString());
}
