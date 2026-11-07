using NetWatch.Core.Intelligence;

namespace NetWatch.Infrastructure.Intelligence;

public static class ProviderRequestFactory
{
    public static HttpRequestMessage Create(PublicIpIndicator ip, string apiKey, ProviderConsentLease consent)
    {
        ArgumentNullException.ThrowIfNull(ip);
        ArgumentNullException.ThrowIfNull(consent);
        consent.CancellationToken.ThrowIfCancellationRequested();
        if (string.IsNullOrEmpty(apiKey) || apiKey.Length > 4096 || apiKey.Any(char.IsControl) || apiKey.Any(char.IsWhiteSpace))
            throw new ArgumentException("A bounded provider credential is required.", nameof(apiKey));
        var escaped = Uri.EscapeDataString(ip.Value);
        var (uri, header) = consent.Provider switch
        {
            ReputationProvider.VirusTotal => ($"https://www.virustotal.com/api/v3/ip_addresses/{escaped}", "x-apikey"),
            ReputationProvider.AbuseIpDb => ($"https://api.abuseipdb.com/api/v2/check?ipAddress={escaped}&maxAgeInDays=90", "Key"),
            ReputationProvider.Otx => ($"https://otx.alienvault.com/api/v1/indicators/{(ip.Value.Contains(':') ? "IPv6" : "IPv4")}/{escaped}/general", "X-OTX-API-KEY"),
            _ => throw new ArgumentOutOfRangeException(nameof(consent))
        };
        var request = new HttpRequestMessage(HttpMethod.Get, uri);
        try
        {
            request.Headers.Add(header, apiKey);
            request.Headers.Accept.Add(new System.Net.Http.Headers.MediaTypeWithQualityHeaderValue("application/json"));
            return request;
        }
        catch { request.Dispose(); throw; }
    }
}
