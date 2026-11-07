using System.Diagnostics.CodeAnalysis;

namespace NetWatch.Core.Intelligence;

public enum ReputationProvider { VirusTotal, AbuseIpDb, Otx }
public sealed record ProviderConsentSnapshot(ReputationProvider Provider, long Revision, bool Enabled);

public sealed class ProviderConsentLease
{
    internal ProviderConsentLease(ReputationProvider provider, long revision, CancellationToken cancellationToken)
    { Provider = provider; Revision = revision; CancellationToken = cancellationToken; }
    public ReputationProvider Provider { get; }
    public long Revision { get; }
    public CancellationToken CancellationToken { get; }
}

public sealed class ProviderConsentLedger : IDisposable
{
    private sealed record State(long Revision, bool Enabled, CancellationTokenSource Cancellation);
    private readonly object _sync = new();
    private readonly Dictionary<ReputationProvider, State> _states = Enum.GetValues<ReputationProvider>()
        .ToDictionary(provider => provider, _ => new State(0, false, new CancellationTokenSource()));
    private bool _disposed;

    public ProviderConsentLedger() { }

    // Only trusted service persistence supplies these snapshots, never pipe claims.
    public ProviderConsentLedger(IReadOnlyList<ProviderConsentSnapshot> snapshots) : this()
    {
        ArgumentNullException.ThrowIfNull(snapshots);
        var items = snapshots.Take(4).ToArray();
        if (items.Length != 3 || items.Any(item => item is null || !Enum.IsDefined(item.Provider) || item.Revision < 0 || (item.Revision == 0 && item.Enabled)) ||
            items.Select(item => item.Provider).Distinct().Count() != 3)
            throw new ArgumentException("Consent persistence is invalid.", nameof(snapshots));
        foreach (var item in items)
            _states[item.Provider] = _states[item.Provider] with { Revision = item.Revision, Enabled = item.Enabled };
    }

    public long Revision(ReputationProvider provider)
    {
        lock (_sync) { Ensure(provider); return _states[provider].Revision; }
    }

    public long Set(ReputationProvider provider, bool enabled, long expectedRevision)
    {
        State previous;
        long revision;
        lock (_sync)
        {
            Ensure(provider);
            previous = _states[provider];
            if (previous.Revision != expectedRevision) throw new InvalidOperationException("Provider consent revision is stale.");
            revision = checked(previous.Revision + 1);
            _states[provider] = new State(revision, enabled, new CancellationTokenSource());
        }
        // Never invoke cancellation callbacks under the ledger lock. Revoking
        // cancels queued/in-flight work best effort; sent requests cannot be recalled.
        try { previous.Cancellation.Cancel(); }
        finally { previous.Cancellation.Dispose(); }
        return revision;
    }

    public bool TryAcquire(ReputationProvider provider, long expectedRevision, [NotNullWhen(true)] out ProviderConsentLease? lease)
    {
        lock (_sync)
        {
            Ensure(provider);
            var state = _states[provider];
            lease = null;
            if (!state.Enabled || state.Revision != expectedRevision) return false;
            lease = new ProviderConsentLease(provider, state.Revision, state.Cancellation.Token);
            return true;
        }
    }

    public void Dispose()
    {
        State[] states;
        lock (_sync)
        {
            if (_disposed) return;
            _disposed = true;
            states = _states.Values.ToArray();
        }
        List<Exception>? failures = null;
        foreach (var state in states)
        {
            try { state.Cancellation.Cancel(); }
            catch (AggregateException exception) { (failures ??= []).AddRange(exception.InnerExceptions); }
            finally { state.Cancellation.Dispose(); }
        }
        if (failures is not null) throw new AggregateException("Consent shutdown callbacks failed after all leases were cancelled.", failures);
    }

    private void Ensure(ReputationProvider provider)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (!Enum.IsDefined(provider)) throw new ArgumentOutOfRangeException(nameof(provider));
    }
}
