using System.Net;
using NetWatch.Core.Processes;

namespace NetWatch.Core.Dns;

// Local-only model. Never accepted by provider transports or diagnostics uploads.
public sealed class LocalDnsObservation
{
    public LocalDnsObservation(ProcessKey? process, string queryName, ushort queryType,
        IEnumerable<IPAddress> answers, DateTimeOffset observedUtc)
    {
        ArgumentNullException.ThrowIfNull(queryName);
        ArgumentNullException.ThrowIfNull(answers);
        if (queryName.Length is < 1 or > 253) throw new ArgumentOutOfRangeException(nameof(queryName));
        if (queryName.Any(char.IsControl) || queryName.Any(char.IsWhiteSpace))
            throw new ArgumentException("A DNS name cannot contain control characters or whitespace.", nameof(queryName));
        var bounded = answers.Take(257).ToArray();
        if (bounded.Length > 256) throw new ArgumentOutOfRangeException(nameof(answers));
        if (bounded.Any(address => address is null)) throw new ArgumentException("DNS answers cannot contain absent addresses.", nameof(answers));
        if (observedUtc < DateTimeOffset.UnixEpoch) throw new ArgumentOutOfRangeException(nameof(observedUtc));
        Process = process;
        QueryName = queryName.TrimEnd('.').ToLowerInvariant();
        if (QueryName.Length == 0) throw new ArgumentException("Root-only DNS query has no domain attribution.", nameof(queryName));
        QueryType = queryType;
        Answers = Array.AsReadOnly(bounded.Select(address => (address.IsIPv4MappedToIPv6 ? address.MapToIPv4() : address).ToString())
            .Distinct(StringComparer.Ordinal).ToArray());
        ObservedUtc = observedUtc.ToUniversalTime();
    }

    public ProcessKey? Process { get; }
    public string QueryName { get; }
    public ushort QueryType { get; }
    public IReadOnlyList<string> Answers { get; }
    public DateTimeOffset ObservedUtc { get; }
}
