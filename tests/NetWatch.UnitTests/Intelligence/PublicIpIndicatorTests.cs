using NetWatch.Core.Intelligence;
using Xunit;

namespace NetWatch.UnitTests.Intelligence;

public sealed class PublicIpIndicatorTests
{
    [Theory]
    [InlineData("1.1.1.1", "1.1.1.1")]
    [InlineData("8.8.8.8", "8.8.8.8")]
    [InlineData("2606:4700:4700:0000:0000:0000:0000:1111", "2606:4700:4700::1111")]
    [InlineData("::ffff:8.8.8.8", "8.8.8.8")]
    public void PublicLiteral_IsCanonicalized(string input, string expected)
    {
        Assert.True(PublicIpIndicator.TryCreate(input, out var indicator));
        Assert.Equal(expected, indicator.Value);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("canary.invalid")]
    [InlineData("https://8.8.8.8")]
    [InlineData("8.8.8.8:443")]
    [InlineData(" 8.8.8.8")]
    [InlineData("1.1.1")]
    [InlineData("0x08080808")]
    [InlineData("010.0.0.1")]
    [InlineData("127.0.0.1")]
    [InlineData("10.1.2.3")]
    [InlineData("172.31.255.255")]
    [InlineData("192.168.0.1")]
    [InlineData("100.64.0.1")]
    [InlineData("169.254.1.1")]
    [InlineData("192.0.2.1")]
    [InlineData("198.51.100.1")]
    [InlineData("203.0.113.1")]
    [InlineData("198.18.0.1")]
    [InlineData("224.0.0.1")]
    [InlineData("255.255.255.255")]
    [InlineData("::1")]
    [InlineData("::ffff:10.0.0.1")]
    [InlineData("fe80::1%3")]
    [InlineData("fc00::1")]
    [InlineData("2001:db8::1")]
    [InlineData("2002:808:808::1")]
    [InlineData("3fff::1")]
    [InlineData("2606:4700::1111%3")]
    public void NonpublicOrNonliteral_IsRejectedWithoutIndicator(string? input)
    {
        Assert.False(PublicIpIndicator.TryCreate(input, out var indicator));
        Assert.Null(indicator);
    }
}
