using NetWatch.Core.Intelligence;
using NetWatch.Infrastructure.Intelligence;
using Xunit;

namespace NetWatch.IntegrationTests.Intelligence;

public sealed class ProviderRequestTests
{
    [Theory]
    [InlineData(ReputationProvider.VirusTotal, "https://www.virustotal.com/api/v3/ip_addresses/8.8.8.8", "x-apikey")]
    [InlineData(ReputationProvider.AbuseIpDb, "https://api.abuseipdb.com/api/v2/check?ipAddress=8.8.8.8&maxAgeInDays=90", "Key")]
    [InlineData(ReputationProvider.Otx, "https://otx.alienvault.com/api/v1/indicators/IPv4/8.8.8.8/general", "X-OTX-API-KEY")]
    public void Requests_ContainOnlyPublicIpAndMinimalProviderProtocol(ReputationProvider provider, string uri, string header)
    {
        using var ledger = new ProviderConsentLedger();
        ledger.Set(provider, true, 0);
        Assert.True(ledger.TryAcquire(provider, 1, out var consent));
        Assert.True(PublicIpIndicator.TryCreate("8.8.8.8", out var ip));
        using var request = ProviderRequestFactory.Create(ip, "synthetic-test-key", consent);
        Assert.Equal(HttpMethod.Get, request.Method);
        Assert.Equal(uri, request.RequestUri!.AbsoluteUri);
        Assert.Equal("synthetic-test-key", Assert.Single(request.Headers.GetValues(header)));
        Assert.Null(request.Content);
        Assert.Equal(2, request.Headers.Count());
        Assert.Equal("application/json", Assert.Single(request.Headers.Accept).MediaType);
    }

    [Fact]
    public void RevokedLease_PreventsEvenRequestConstruction()
    {
        using var ledger = new ProviderConsentLedger();
        ledger.Set(ReputationProvider.Otx, true, 0);
        Assert.True(ledger.TryAcquire(ReputationProvider.Otx, 1, out var consent));
        ledger.Set(ReputationProvider.Otx, false, 1);
        Assert.True(PublicIpIndicator.TryCreate("1.1.1.1", out var ip));
        Assert.ThrowsAny<OperationCanceledException>(() => ProviderRequestFactory.Create(ip, "synthetic-test-key", consent));
    }
}
