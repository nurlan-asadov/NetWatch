using NetWatch.Core.Capture;

namespace NetWatch.Core.Dns;

public enum DnsConfidence { Unknown, Uncertain, Probable, Confirmed }
public sealed record DnsAttribution(DnsConfidence Confidence, IReadOnlyList<string> Domains, string Reason);

// Called by the single ordered correlation worker, never concurrently by ETW callbacks.
public sealed class DnsCorrelator
{
    private readonly Queue<LocalDnsObservation> _observations = new();
    private readonly int _capacity;
    private readonly TimeSpan _window;

    public DnsCorrelator(int capacity, TimeSpan window)
    {
        if (capacity is < 1 or > 100_000) throw new ArgumentOutOfRangeException(nameof(capacity));
        if (window <= TimeSpan.Zero || window > TimeSpan.FromDays(1)) throw new ArgumentOutOfRangeException(nameof(window));
        _capacity = capacity;
        _window = window;
    }

    public int Count => _observations.Count;

    public void Observe(LocalDnsObservation observation)
    {
        ArgumentNullException.ThrowIfNull(observation);
        if (_observations.Count == _capacity) _observations.Dequeue();
        _observations.Enqueue(observation);
    }

    public DnsAttribution Correlate(NetworkObservation connection)
    {
        ArgumentNullException.ThrowIfNull(connection);
        if (connection.Process is null || connection.RemoteAddress is null)
            return new(DnsConfidence.Unknown, Array.Empty<string>(), "LifetimeOrRemoteUnavailable");
        var address = connection.RemoteAddress.ToString();
        var domains = _observations.Where(dns => dns.Process == connection.Process
                && dns.ObservedUtc <= connection.ObservedUtc && connection.ObservedUtc - dns.ObservedUtc <= _window
                && dns.Answers.Contains(address, StringComparer.Ordinal))
            .Select(dns => dns.QueryName).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal).ToArray();
        return domains.Length switch
        {
            0 => new(DnsConfidence.Unknown, Array.Empty<string>(), "NoMatchingLifetimeAnswer"),
            1 => new(DnsConfidence.Probable, Array.AsReadOnly(domains), "SameLifetimeAndAnswerWithinWindow"),
            _ => new(DnsConfidence.Uncertain, Array.AsReadOnly(domains), "SharedAnswerMultipleDomains")
        };
    }
}
