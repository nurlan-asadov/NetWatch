using System.Net;
using System.Text;
using NetWatch.Core.Intelligence;
using NetWatch.Infrastructure.Intelligence;
using Xunit;

namespace NetWatch.IntegrationTests.Intelligence;

public sealed class ReputationClientTests
{
    [Fact]
    public async Task TruncatedResponseBody_ReturnsSanitizedUnavailableInsteadOfFaulting()
    {
        using var consent = Enable(ReputationProvider.Otx, out var lease);
        using var transport = new FakeTransport(_ => new HttpResponseMessage(HttpStatusCode.OK) { Content = new StreamContent(new TruncatedStream()) });
        using var client = new ReputationClient(TimeProvider.System, transport);
        var result = await client.LookupAsync(Ip(), "synthetic-test-key", lease, TestContext.Current.CancellationToken);
        Assert.Equal(ProviderResultStatus.Unavailable, result.Status);
        Assert.Equal("ProviderNetworkFailure", result.ReasonCode);
        Assert.DoesNotContain("synthetic-body.invalid", result.ToString());
    }

    [Theory]
    [InlineData(ReputationProvider.VirusTotal, "{\"data\":{\"id\":\"8.8.8.8\",\"attributes\":{\"last_analysis_stats\":{\"malicious\":2,\"suspicious\":1}}}}", 2, 1, null, null)]
    [InlineData(ReputationProvider.AbuseIpDb, "{\"data\":{\"ipAddress\":\"8.8.8.8\",\"abuseConfidenceScore\":75}}", null, null, 75, null)]
    [InlineData(ReputationProvider.Otx, "{\"indicator\":\"8.8.8.8\",\"pulse_info\":{\"count\":4}}", null, null, null, 4)]
    public async Task ProviderSchemas_PreserveIndependentFindings(ReputationProvider provider, string json, int? malicious, int? suspicious, int? abuse, int? pulses)
    {
        using var consent = Enable(provider, out var lease);
        using var transport = new FakeTransport(_ => new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(json, Encoding.UTF8, "application/json") });
        using var client = new ReputationClient(TimeProvider.System, transport);
        var result = await client.LookupAsync(Ip(), "synthetic-test-key", lease, TestContext.Current.CancellationToken);
        Assert.Equal(ProviderResultStatus.Checked, result.Status);
        Assert.Equal(provider, result.Provider);
        Assert.Equal("8.8.8.8", result.Ip);
        Assert.Equal(malicious, result.MaliciousDetections);
        Assert.Equal(suspicious, result.SuspiciousDetections);
        Assert.Equal(abuse, result.AbuseConfidence);
        Assert.Equal(pulses, result.PulseCount);
        Assert.Equal(1, transport.Calls);
    }

    [Fact]
    public async Task RevocationBeforeDispatch_PerformsNoHttpCall()
    {
        using var consent = Enable(ReputationProvider.VirusTotal, out var lease);
        consent.Set(ReputationProvider.VirusTotal, false, 1);
        using var transport = new FakeTransport(_ => new HttpResponseMessage(HttpStatusCode.OK));
        using var client = new ReputationClient(TimeProvider.System, transport);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => client.LookupAsync(Ip(), "synthetic-test-key", lease, TestContext.Current.CancellationToken));
        Assert.Equal(0, transport.Calls);
    }

    [Fact]
    public async Task RateLimitedResponse_PreservesRetryAfterWithoutReadingBody()
    {
        using var consent = Enable(ReputationProvider.VirusTotal, out var lease);
        using var transport = new FakeTransport(_ =>
        {
            var response = new HttpResponseMessage(HttpStatusCode.TooManyRequests);
            response.Headers.RetryAfter = new System.Net.Http.Headers.RetryConditionHeaderValue(TimeSpan.FromSeconds(37));
            return response;
        });
        using var client = new ReputationClient(TimeProvider.System, transport);
        var result = await client.LookupAsync(Ip(), "synthetic-test-key", lease, TestContext.Current.CancellationToken);
        Assert.Equal(ProviderResultStatus.RateLimited, result.Status);
        Assert.Equal(TimeSpan.FromSeconds(37), result.RetryAfter);
    }

    [Fact]
    public async Task Redirect_IsNotFollowedOrReflectedInSafeError()
    {
        using var consent = Enable(ReputationProvider.Otx, out var lease);
        using var transport = new FakeTransport(_ =>
        {
            var response = new HttpResponseMessage(HttpStatusCode.Redirect);
            response.Headers.Location = new Uri("https://synthetic-do-not-send.invalid/");
            return response;
        });
        using var client = new ReputationClient(TimeProvider.System, transport);
        var result = await client.LookupAsync(Ip(), "synthetic-test-key", lease, TestContext.Current.CancellationToken);
        Assert.Equal(ProviderResultStatus.Unavailable, result.Status);
        Assert.Equal("UnexpectedHttpStatus", result.ReasonCode);
        Assert.Equal(1, transport.Calls);
        Assert.DoesNotContain("synthetic-do-not-send", result.ToString());
    }

    [Theory]
    [InlineData("{\"data\":{\"ipAddress\":\"8.8.8.8\",\"abuseConfidenceScore\":101}}")]
    [InlineData("{\"data\":{\"ipAddress\":\"1.1.1.1\",\"abuseConfidenceScore\":20}}")]
    [InlineData("{\"synthetic-private.invalid\":\"malformed\"}")]
    public async Task InvalidProviderReply_DoesNotInventScoreOrLeakBody(string json)
    {
        using var consent = Enable(ReputationProvider.AbuseIpDb, out var lease);
        using var transport = new FakeTransport(_ => new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(json) });
        using var client = new ReputationClient(TimeProvider.System, transport);
        var result = await client.LookupAsync(Ip(), "synthetic-test-key", lease, TestContext.Current.CancellationToken);
        Assert.Equal(ProviderResultStatus.InvalidResponse, result.Status);
        Assert.Null(result.AbuseConfidence);
        Assert.DoesNotContain("synthetic-private", result.ToString());
    }

    private static PublicIpIndicator Ip()
    {
        Assert.True(PublicIpIndicator.TryCreate("8.8.8.8", out var indicator));
        return indicator;
    }

    private static ProviderConsentLedger Enable(ReputationProvider provider, out ProviderConsentLease lease)
    {
        var ledger = new ProviderConsentLedger();
        ledger.Set(provider, true, 0);
        Assert.True(ledger.TryAcquire(provider, 1, out var acquired));
        lease = acquired;
        return ledger;
    }

    private sealed class FakeTransport(Func<HttpRequestMessage, HttpResponseMessage> reply) : HttpMessageHandler
    {
        public int Calls { get; private set; }
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            Calls++;
            return Task.FromResult(reply(request));
        }
    }

    private sealed class TruncatedStream : Stream
    {
        private bool _started;
        public override bool CanRead => true;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => throw new NotSupportedException();
        public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }
        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (_started) throw new HttpIOException(HttpRequestError.ResponseEnded, "synthetic-body.invalid private response fragment");
            _started = true;
            buffer.Span[0] = (byte)'{';
            return ValueTask.FromResult(1);
        }
        public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();
        public override void Flush() => throw new NotSupportedException();
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }
}
