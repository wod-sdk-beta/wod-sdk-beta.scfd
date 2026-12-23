using AwesomeAssertions;

using WoD.Sdk.Beta.Be.Scfd.Collection.Challenges;
using WoD.Sdk.Beta.Be.Scfd.Collection.DependencyInjection;
using WoD.Sdk.Beta.Be.Scfd.Collection.Fetching;
using WoD.Sdk.Beta.Be.Scfd.Collection.Readers;

namespace Scfd.Collection.Tests.Unit.Fetching;

public sealed class RobotsRulesTests
{
    [Fact]
    public void Allows_ShouldUseSpecificGroupsAndLongestPaths_WhenRulesOverlap()
    {
        var rules = RobotsRules.Parse(
            """
            User-agent: *
            Disallow: /
            User-agent: SCFD
            Disallow: /private
            Allow: /private/open
            Disallow: /*?draft=1$
            Crawl-delay: 7.5
            User-agent: SCFD
            Allow: /private/open
            """, "SCFD/0.1 (+https://example.com)");

        rules.IsAllowed(new Uri("https://example.com/public")).Should().BeTrue();
        rules.IsAllowed(new Uri("https://example.com/private/closed")).Should().BeFalse();
        rules.IsAllowed(new Uri("https://example.com/private/open/a")).Should().BeTrue();
        rules.IsAllowed(new Uri("https://example.com/public?draft=1")).Should().BeFalse();
        rules.IsAllowed(new Uri("https://example.com/public?draft=10")).Should().BeTrue();
        rules.CrawlDelay.Should().Be(TimeSpan.FromSeconds(7.5));
    }

    [Fact]
    public void Allows_ShouldPreferAllowAtEqualSpecificity_AndIgnoreEmptyDisallow()
    {
        var rules = RobotsRules.Parse("User-agent: *\nDisallow:\nDisallow: /a\nAllow: /a", "SCFD/0.1");
        rules.IsAllowed(new Uri("https://example.com/a")).Should().BeTrue();
        rules.IsAllowed(new Uri("https://example.com/b")).Should().BeTrue();
    }

    [Theory]
    [InlineData("User-agent: *\nDisallow: *?sort=", "/list?sort=price")]
    [InlineData("User-agent: *\nSitemap: https://example.com/sitemap.xml\nUser-agent: other\nDisallow: /", "/event")]
    [InlineData("User-agent: *\nAllow: /page\nDisallow: /*.htm", "/page.htm")]
    [InlineData("User-agent: *\nDisallow: /*search[filter_float_price:to]", "/list?search%5Bfilter_float_price%3Ato%5D=1")]
    [InlineData("User-agent: *\nDisallow: /*search%5Border%5D", "/list?search[order]=new")]
    [InlineData("User-agent: SCFD/0.1\nDisallow: /", "/event")]
    [InlineData("User-agent: SCFD*\nDisallow: /", "/event")]
    [InlineData("User-agent: *\rDisallow: /", "/event")]
    public void Allows_ShouldRefuse_WhenTheSiteWroteARuleForThePath(string robots, string path)
    {
        RobotsRules.Parse(robots, "SCFD/0.1").IsAllowed(new Uri("https://example.com" + path)).Should().BeFalse();
    }

    [Theory]
    [InlineData("User-agent: *\nDisallow: /folder\nAllow: /*.html", "/folder/a.html")]
    [InlineData("User-agent: *\nDisallow: /a\nAllow: *.html", "/a/x.html")]
    [InlineData("User-agent: *\nDisallow: /list\nAllow: /list?f[a]", "/list?f%5Ba%5D=1")]
    [InlineData("User-agent: *\nDisallow: /\nUser-agent: SCFD/0.1\nAllow: /", "/event")]
    [InlineData("User-agent: *\nDisallow: /a:bc\nAllow: /a%3Ab", "/a%3Abc")]
    public void Allows_ShouldKeepRefusing_WhenOnlyANewlyReadRuleWouldOpenThePath(string robots, string path)
    {
        RobotsRules.Parse(robots, "SCFD/0.1").IsAllowed(new Uri("https://example.com" + path)).Should().BeFalse();
    }

    [Theory]
    [InlineData("User-agent: *\nDisallow: /*.htm$\nAllow: /*.htm$", "/page.htm")]
    [InlineData("User-agent: *\nDisallow: *?sort=\nAllow: /list?sort=price", "/list?sort=price")]
    public void Allows_ShouldKeepTheAllow_WhenItIsAtLeastAsSpecific(string robots, string path)
    {
        RobotsRules.Parse(robots, "SCFD/0.1").IsAllowed(new Uri("https://example.com" + path)).Should().BeTrue();
    }

    [Theory]
    [InlineData('[')]
    [InlineData(']')]
    [InlineData(':')]
    [InlineData('@')]
    [InlineData('!')]
    [InlineData('\'')]
    [InlineData('(')]
    [InlineData(')')]
    [InlineData(',')]
    [InlineData(';')]
    public void Allows_ShouldLetTheAllowWinATie_WhenBothRulesHoldAReservedCharacter(char reserved)
    {
        string path = $"/a{reserved}b";
        var rules = RobotsRules.Parse($"User-agent: *\nDisallow: {path}\nAllow: {path}", "SCFD/0.1");

        rules.IsAllowed(new Uri("https://example.com" + path)).Should().BeTrue();
    }

    [Fact]
    public void CrawlDelay_ShouldKeepTheLongerDelay_WhenAGroupNamesUsWithAVersion()
    {
        RobotsRules.Parse("User-agent: *\nCrawl-delay: 10\nUser-agent: SCFD/0.1\nDisallow: /x", "SCFD/0.1")
            .CrawlDelay.Should().Be(TimeSpan.FromSeconds(10));
    }

    [Theory]
    [InlineData("120", 120)]
    [InlineData("86400", 86_400)]
    [InlineData("604800", 86_400)]
    [InlineData("99999999999999999999", 86_400)]
    public void CrawlDelay_ShouldBeObeyedAsStated_UpToOneDay(string stated, int seconds)
    {
        RobotsRules.Parse("User-agent: *\nCrawl-delay: " + stated, "SCFD/0.1").CrawlDelay.Should().Be(TimeSpan.FromSeconds(seconds));
    }

    [Fact]
    public void Allows_ShouldNormalizeUtf8AndUnreservedPercentEncoding()
    {
        var rules = RobotsRules.Parse("\uFEFFUser-agent: *\nDisallow: /~private\nDisallow: /каталог", "SCFD/0.1");
        rules.IsAllowed(new Uri("https://example.com/%7eprivate/a")).Should().BeFalse();
        rules.IsAllowed(new Uri("https://example.com/%D0%BA%D0%B0%D1%82%D0%B0%D0%BB%D0%BE%D0%B3/a")).Should().BeFalse();
    }
}
