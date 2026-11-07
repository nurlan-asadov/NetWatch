using System.Net;
using System.Text.Json;
using NetWatch.Core.Intelligence;

namespace NetWatch.Infrastructure.Intelligence;

public enum ProviderResultStatus { Checked, RateLimited, AuthenticationFailed, Unavailable, InvalidResponse }
public sealed record ReputationResult(ReputationProvider Provider, string Ip, ProviderResultStatus Status,
    int? MaliciousDetections, int? SuspiciousDetections, int? AbuseConfidence, int? PulseCount,
    DateTimeOffset CheckedUtc, TimeSpan? RetryAfter, string ReasonCode);

public sealed class ReputationClient : IDisposable
{
    private const int MaximumResponseBytes = 1024 * 1024;
    private readonly TimeProvider _clock;
    private readonly HttpClient _client;

    public ReputationClient(TimeProvider clock, HttpMessageHandler? transport = null)
    {
        ArgumentNullException.ThrowIfNull(clock);
        _clock = clock;
        _client = new HttpClient(transport ?? new SocketsHttpHandler
        {
            AllowAutoRedirect = false,
            UseCookies = false,
            MaxConnectionsPerServer = 2,
            ConnectTimeout = TimeSpan.FromSeconds(10),
            PooledConnectionLifetime = TimeSpan.FromMinutes(5),
            MaxResponseHeadersLength = 16,
            AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate
        }, disposeHandler: true)
        { Timeout = Timeout.InfiniteTimeSpan };
    }

    public async Task<ReputationResult> LookupAsync(PublicIpIndicator ip, string apiKey, ProviderConsentLease consent, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(ip);
        ArgumentNullException.ThrowIfNull(consent);
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, consent.CancellationToken);
        deadline.CancelAfter(TimeSpan.FromSeconds(15));
        var token = deadline.Token;
        token.ThrowIfCancellationRequested();
        using var request = ProviderRequestFactory.Create(ip, apiKey, consent);
        try
        {
            // Immediately recheck current lease just before dispatch. Revocation
            // cancels in-flight transport best effort, but cannot recall sent data.
            token.ThrowIfCancellationRequested();
            using var response = await _client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, token);
            if (response.StatusCode == HttpStatusCode.TooManyRequests)
            {
                var retry = response.Headers.RetryAfter?.Delta
                    ?? response.Headers.RetryAfter?.Date - _clock.GetUtcNow();
                if (retry is not null) retry = TimeSpan.FromSeconds(Math.Clamp(retry.Value.TotalSeconds, 0, 86400));
                return Result(ProviderResultStatus.RateLimited, "ProviderRateLimited", retry: retry);
            }
            if (response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
                return Result(ProviderResultStatus.AuthenticationFailed, "ProviderAuthenticationFailed");
            if (!response.IsSuccessStatusCode) return Result(ProviderResultStatus.Unavailable, "UnexpectedHttpStatus");
            if (response.Content.Headers.ContentLength > MaximumResponseBytes)
                return Result(ProviderResultStatus.InvalidResponse, "ResponseTooLarge");
            await using var stream = await response.Content.ReadAsStreamAsync(token);
            using var content = new MemoryStream();
            var buffer = new byte[8192];
            while (true)
            {
                var read = await stream.ReadAsync(buffer, token);
                if (read == 0) break;
                if (content.Length + read > MaximumResponseBytes) return Result(ProviderResultStatus.InvalidResponse, "ResponseTooLarge");
                content.Write(buffer, 0, read);
            }
            using var document = JsonDocument.Parse(content.ToArray(), new JsonDocumentOptions { MaxDepth = 32 });
            var root = document.RootElement;
            switch (consent.Provider)
            {
                case ReputationProvider.VirusTotal:
                    var data = root.GetProperty("data");
                    ValidateReturnedIp(data.GetProperty("id").GetString());
                    var stats = data.GetProperty("attributes").GetProperty("last_analysis_stats");
                    return Result(ProviderResultStatus.Checked, "ProviderFindings", malicious: Count(stats.GetProperty("malicious")), suspicious: Count(stats.GetProperty("suspicious")));
                case ReputationProvider.AbuseIpDb:
                    var abuse = root.GetProperty("data");
                    ValidateReturnedIp(abuse.GetProperty("ipAddress").GetString());
                    var score = Count(abuse.GetProperty("abuseConfidenceScore"));
                    if (score > 100) throw new InvalidDataException("Provider score is outside its range.");
                    return Result(ProviderResultStatus.Checked, "ProviderFindings", abuse: score);
                case ReputationProvider.Otx:
                    ValidateReturnedIp(root.GetProperty("indicator").GetString());
                    return Result(ProviderResultStatus.Checked, "PulseAssociationsNotProofOfMalice", pulses: Count(root.GetProperty("pulse_info").GetProperty("count")));
                default: throw new InvalidDataException("Unsupported provider response.");
            }
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested && !consent.CancellationToken.IsCancellationRequested)
        { return Result(ProviderResultStatus.Unavailable, "ProviderTimeout"); }
        catch (HttpRequestException) { return Result(ProviderResultStatus.Unavailable, "ProviderNetworkFailure"); }
        catch (Exception exception) when (exception is JsonException or KeyNotFoundException or InvalidOperationException or FormatException or InvalidDataException or OverflowException)
        { return Result(ProviderResultStatus.InvalidResponse, "MalformedProviderResponse"); }
        catch (IOException) { return Result(ProviderResultStatus.Unavailable, "ProviderNetworkFailure"); }

        ReputationResult Result(ProviderResultStatus status, string reason, int? malicious = null, int? suspicious = null,
            int? abuse = null, int? pulses = null, TimeSpan? retry = null) =>
            new(consent.Provider, ip.Value, status, malicious, suspicious, abuse, pulses, _clock.GetUtcNow(), retry, reason);

        void ValidateReturnedIp(string? value)
        {
            if (!PublicIpIndicator.TryCreate(value, out var returned) || returned != ip)
                throw new InvalidDataException("Provider response does not match the requested IP.");
        }
    }

    private static int Count(JsonElement value)
    {
        var count = value.GetInt32();
        if (count < 0) throw new InvalidDataException("Provider count must not be negative.");
        return count;
    }

    public void Dispose() => _client.Dispose();
}
