using AwesomeAssertions;
using WoD.Sdk.Beta.Be.Ore.Testing.Urls;

namespace Ore.Testing.Tests.Unit.Urls;

/// <summary>Tests the URL checks on sample addresses.</summary>
public sealed class UrlChecksTests
{
    private const string Subject = "sample URL";
    private const int MaxLength = 100;

    /// <summary>A canonical http or https address passes, with or without the DNS host rule.</summary>
    [Theory]
    [InlineData("https://example.com/")]
    [InlineData("http://example.com/")]
    [InlineData("https://example.com/events?page=2")]
    public void FailureOf_ShouldPass_ACanonicalAbsoluteHttpAddress(string url)
    {
        UrlChecks.FailureOf(new Uri(url), Subject, MaxLength, requireDnsHost: true).Should().BeNull();
        UrlChecks.FailureOf(new Uri(url), Subject, MaxLength, requireDnsHost: false).Should().BeNull();
    }

    /// <summary>A missing address fails, naming the subject.</summary>
    [Fact]
    public void FailureOf_ShouldFail_AMissingAddress()
    {
        UrlChecks.FailureOf(null, Subject, MaxLength, requireDnsHost: false).Should().Be("Supply the sample URL.");
    }

    /// <summary>A relative address or another scheme fails.</summary>
    [Theory]
    [InlineData("/events", UriKind.Relative)]
    [InlineData("ftp://example.com/", UriKind.Absolute)]
    [InlineData("mailto:desk@example.com", UriKind.Absolute)]
    public void FailureOf_ShouldFail_AnAddressThatIsNotAbsoluteHttpOrHttps(string url, UriKind kind)
    {
        UrlChecks.FailureOf(new Uri(url, kind), Subject, MaxLength, requireDnsHost: false).Should().Contain("absolute http or https");
    }

    /// <summary>User information fails, whatever the host.</summary>
    [Theory]
    [InlineData("https://user:pw@example.com/")]
    [InlineData("https://user@example.com/events")]
    [InlineData("https://user:pw@example.com:8443/")]
    [InlineData("https://user:pw@[2001:db8::1]/")]
    public void FailureOf_ShouldFail_UserInformation(string url)
    {
        UrlChecks.FailureOf(new Uri(url), Subject, MaxLength, requireDnsHost: true).Should().Contain("user information").And.Contain(Subject);
    }

    /// <summary>An IP literal host fails the DNS host rule and passes without it.</summary>
    [Theory]
    [InlineData("http://127.0.0.1/")]
    [InlineData("https://10.0.0.5/")]
    [InlineData("https://192.168.1.10:8443/events")]
    [InlineData("https://[::1]/")]
    [InlineData("https://[2001:db8::1]/")]
    [InlineData("https://[2001:db8::1]:8443/events")]
    public void FailureOf_ShouldFail_AnIpLiteralHost_OnlyUnderTheDnsHostRule(string url)
    {
        UrlChecks.FailureOf(new Uri(url), Subject, MaxLength, requireDnsHost: true).Should().Contain("DNS host name").And.Contain(Subject);
        UrlChecks.FailureOf(new Uri(url), Subject, MaxLength, requireDnsHost: false).Should().BeNull();
    }

    /// <summary>A decimal host reads as an IPv4 address: it fails the DNS host rule.</summary>
    [Fact]
    public void FailureOf_ShouldFail_ADecimalHostUnderTheDnsHostRule()
    {
        UrlChecks.FailureOf(new Uri("http://2130706433/"), Subject, MaxLength, requireDnsHost: true).Should().Contain("DNS host name");
    }

    /// <summary>G8: a host .NET reads as Basic, not Dns, fails the DNS host rule.</summary>
    [Fact]
    public void FailureOf_ShouldFail_AHostThatIsNoDnsName_UnderTheDnsHostRule()
    {
        var url = new Uri("https://-host.example/");

        url.HostNameType.Should().NotBe(UriHostNameType.Dns);
        UrlChecks.FailureOf(url, Subject, MaxLength, requireDnsHost: true).Should().Contain("DNS host name");
    }

    /// <summary>A DNS host passes the DNS host rule even when it looks like an address.</summary>
    [Theory]
    [InlineData("https://example.com:8443/events")]
    [InlineData("https://1.2.3.4.nip.io/")]
    [InlineData("https://xn--80aswg.xn--p1ai/")]
    [InlineData("http://localhost/")]
    public void FailureOf_ShouldPass_ADnsHostThatLooksLikeAnAddress(string url)
    {
        UrlChecks.FailureOf(new Uri(url), Subject, MaxLength, requireDnsHost: true).Should().BeNull();
    }

    /// <summary>A fragment fails.</summary>
    [Fact]
    public void FailureOf_ShouldFail_AFragment()
    {
        UrlChecks.FailureOf(new Uri("https://example.com/#top"), Subject, MaxLength, requireDnsHost: false).Should().Contain("fragment");
    }

    /// <summary>An address written other than its absolute form fails.</summary>
    [Theory]
    [InlineData("HTTPS://example.com/")]
    [InlineData("https://Example.com/")]
    [InlineData("https://example.com")]
    [InlineData("https://example.com:443/")]
    public void FailureOf_ShouldFail_AnAddressNotWrittenAsItsAbsoluteForm(string url)
    {
        UrlChecks.FailureOf(new Uri(url), Subject, MaxLength, requireDnsHost: false).Should().Contain("exactly as its absolute form");
    }

    /// <summary>An absolute form at the limit passes; one over it fails.</summary>
    [Fact]
    public void FailureOf_ShouldPass_AnAddressAtTheLimit_AndFailOneOverIt()
    {
        var atLimit = "https://example.com/" + new string('p', MaxLength - "https://example.com/".Length);

        UrlChecks.FailureOf(new Uri(atLimit), Subject, MaxLength, requireDnsHost: false).Should().BeNull();
        UrlChecks.FailureOf(new Uri(atLimit + "p"), Subject, MaxLength, requireDnsHost: false).Should().Be("Supply the sample URL within 100 characters.");
    }
}
