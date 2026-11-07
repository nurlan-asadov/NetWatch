using System.Diagnostics.CodeAnalysis;
using System.Net;
using System.Net.Sockets;

namespace NetWatch.Core.Intelligence;

public sealed record PublicIpIndicator
{
    // Conservative deny policy from IANA special-purpose registries, reviewed
    // 2026-11-07. Even globally reachable special-purpose exceptions are denied.
    // Eligibility is not a claim of ownership, actual routing, or safety.
    private static readonly IPNetwork[] DeniedV4 = Parse(
        "0.0.0.0/8", "10.0.0.0/8", "100.64.0.0/10", "127.0.0.0/8", "169.254.0.0/16",
        "172.16.0.0/12", "192.0.0.0/24", "192.0.2.0/24", "192.31.196.0/24", "192.52.193.0/24",
        "192.88.99.0/24", "192.168.0.0/16", "192.175.48.0/24", "198.18.0.0/15",
        "198.51.100.0/24", "203.0.113.0/24", "224.0.0.0/4", "240.0.0.0/4");
    private static readonly IPNetwork V6Unicast = IPNetwork.Parse("2000::/3");
    private static readonly IPNetwork[] DeniedV6 = Parse("2001::/23", "2001:db8::/32", "2002::/16", "2620:4f:8000::/48", "3fff::/20");

    private PublicIpIndicator(string value) => Value = value;
    public string Value { get; }

    public static bool TryCreate(string? input, [NotNullWhen(true)] out PublicIpIndicator? indicator)
    {
        indicator = null;
        if (string.IsNullOrEmpty(input) || input.Length > 45 || input.Any(char.IsWhiteSpace)
            || input.IndexOfAny(['%', '[', ']', '/']) >= 0 || !IPAddress.TryParse(input, out var address)) return false;
        if (!input.Contains(':'))
        {
            // IPAddress accepts legacy shortened/octal/hex forms; a provider
            // indicator must instead be an explicit dotted-decimal literal.
            var parts = input.Split('.');
            if (parts.Length != 4 || parts.Any(part => part.Length is < 1 or > 3
                || part.Length > 1 && part[0] == '0' || part.Any(c => c is < '0' or > '9'))) return false;
        }
        if (address.IsIPv4MappedToIPv6) address = address.MapToIPv4();
        if (address.AddressFamily == AddressFamily.InterNetwork)
        {
            if (DeniedV4.Any(network => network.Contains(address))) return false;
        }
        else if (address.AddressFamily != AddressFamily.InterNetworkV6 || address.ScopeId != 0
            || !V6Unicast.Contains(address) || DeniedV6.Any(network => network.Contains(address))) return false;
        indicator = new PublicIpIndicator(address.ToString());
        return true;
    }

    private static IPNetwork[] Parse(params string[] ranges) => ranges.Select(IPNetwork.Parse).ToArray();
}
