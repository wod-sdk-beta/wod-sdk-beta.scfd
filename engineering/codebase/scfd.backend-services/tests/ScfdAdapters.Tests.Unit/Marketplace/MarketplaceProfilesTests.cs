using WoD.Sdk.Beta.Be.Platforms.Enums;
using AwesomeAssertions;
using WoD.Sdk.Beta.Be.Scfd.Extraction;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.Eca.ContentPublishers.Constants;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Models;
using WoD.Sdk.Beta.Be.Eca.Testing.ContentSources;
using WoD.Sdk.Beta.Be.ScfdAdapters.BirBir;
using WoD.Sdk.Beta.Be.ScfdAdapters.Joymee;
using WoD.Sdk.Beta.Be.ScfdAdapters.Olx;
using WoD.Sdk.Beta.Be.Scfd.Sources.Olx;
using WoD.Sdk.Beta.Be.ScfdAdapters.Module.Marketplace;
using WoD.Sdk.Beta.Be.Scfd.Sources.Enums;

namespace ScfdAdapters.Tests.Unit.Marketplace;

public sealed class MarketplaceProfilesTests
{
    /// <summary>Every marketplace site states a publisher description, which a content publisher always has.</summary>
    [Fact]
    public void Sites_ShouldStateADescriptionThatFitsThePublisherColumn()
    {
        MarketplaceSite[] sites =
        [
            MarketplaceSite.Olx, MarketplaceSite.Joymee, MarketplaceSite.Realting, MarketplaceSite.Realt24, MarketplaceSite.SalomUy,
            MarketplaceSite.Immo, MarketplaceSite.Etagi, MarketplaceSite.Hata, MarketplaceSite.Uybor, MarketplaceSite.BirBir,
            MarketplaceSite.BirBirCollection, MarketplaceSite.Domtut,
        ];

        sites.Should().OnlyContain(site => !string.IsNullOrWhiteSpace(site.Description) && site.Description == site.Description.Trim()
            && site.Description.Length <= ContentPublisherConstants.MaxDescriptionLength);
    }

    /// <summary>A marketplace source key, its publisher key plus <c>_website</c>, passes the content source checks.</summary>
    [Fact]
    public void Sites_ShouldYieldWebsiteSourceKeysTheValidatorAccepts()
    {
        foreach (MarketplaceSite site in MarketplaceProfiles.All.SelectMany(profile => profile.Searches).Select(search => search.Site).Distinct())
        {
            var spec = MarketplaceProvisioner.SpecOf(site);

            ContentSourceSpecChecks.SpecValid(spec).Should().BeEmpty($"site '{site.Key}' yields a valid source specification");
            spec.PlatformInstanceType.Should().Be(PlatformInstanceType.Other, $"site '{site.Key}' is a web source");
            spec.ReadMethod.Should().Be(site.ReadMethod, $"site '{site.Key}' reads the way its profile says");
            spec.Url.AbsolutePath.Should().Be(site.IsImportOnly ? "/import" : "/", $"site '{site.Key}' keeps an import source apart from a collection source of its host");
            spec.Url.IdnHost.Should().Be(site.Host, $"site '{site.Key}' keeps its host");
        }
    }

    [Fact]
    public void Profiles_ShouldHaveDistinctKeysTenantsAndSearches()
    {
        MarketplaceProfiles.All.Select(profile => profile.Key).Should().OnlyHaveUniqueItems();
        MarketplaceProfiles.All.Select(profile => profile.TenantSlug).Should().OnlyHaveUniqueItems();
        foreach (MarketplaceProfile profile in MarketplaceProfiles.All)
        {
            profile.Searches.Should().NotBeEmpty();
            profile.Searches.Select(search => search.Key).Should().OnlyHaveUniqueItems();
            profile.Searches.Select(search => (search.Site, search.Url)).Should().OnlyHaveUniqueItems();
            int items = profile.Limits.MaxItems!.Value;
            profile.Limits.MaxPages.Should().BeInRange(Math.Min(items + 1, PipelineConstants.MaxPagesCap), Math.Min(items + 5, PipelineConstants.MaxPagesCap),
                "a capture run's pages count each ad it reads plus the newest search pages, up to registration's cap; a profile past the cap collects in staged runs");
            profile.CaptureEvery.Should().BeGreaterThanOrEqualTo(TimeSpan.FromHours(1));
        }
    }

    [Fact]
    public void Searches_ShouldBePublicOlxCatalogUrlsReadNewestFirst()
    {
        var reader = new OlxCaptureReader();
        foreach (MarketplaceSearch search in MarketplaceProfiles.All.SelectMany(profile => profile.Searches))
        {
            var url = new Uri(search.Url);
            url.IdnHost.Should().Be(search.Site.Host, search.Key);

            if (search.Site != MarketplaceSite.Olx)
                continue;

            reader.IsAllowed(url).Should().BeTrue(search.Key);
            Uri.UnescapeDataString(url.Query).Should().Be("?search[order]=created_at:desc", search.Key);
        }
    }

    /// <summary>A search of a planned site names the target that starts from its URL.</summary>
    [Fact]
    public void Searches_ShouldNameThePlansTargetOfTheirUrl_AndNoneOnASiteWithoutAPlan()
    {
        foreach (MarketplaceSearch search in MarketplaceProfiles.All.SelectMany(profile => profile.Searches))
            search.TargetKey.Should().Be(OlxPipelinePlan.Declaration.Targets.SingleOrDefault(target => target.Url == search.Url)?.Key, search.Key);
        MarketplaceProfiles.Listings.Searches.Select(search => search.TargetKey).OfType<string>().Should()
            .BeEquivalentTo(OlxPipelinePlan.Declaration.Targets.Select(target => target.Key), "the sample collects every target");
        MarketplaceProfiles.Haven.Searches.Count(search => search.TargetKey is not null).Should().Be(3);
    }

    [Fact]
    public void Haven_ShouldReadOnlyTashkentResidentialRent()
    {
        MarketplaceProfile haven = MarketplaceProfiles.Find("haven")!;

        haven.TenantSlug.Should().Be("haven");
        haven.Consumer.Should().Be("haven-supply");
        haven.Searches.Where(search => search.Site == MarketplaceSite.Olx).Should().OnlyContain(search => search.Url.StartsWith("https://www.olx.uz/nedvizhimost/", StringComparison.Ordinal)
            && search.Url.Contains("/tashkent/", StringComparison.Ordinal) && !search.Url.Contains("prodazha", StringComparison.Ordinal));
        haven.Searches.Where(search => search.Site.IsImportOnly).Select(search => search.Site)
            .Should().BeEquivalentTo(new[] { MarketplaceSite.BirBir, MarketplaceSite.Domtut });
        var joymee = haven.Searches.Single(search => search.Site == MarketplaceSite.Joymee);
        new JoymeeCaptureReader().IsAllowed(new Uri(joymee.Url)).Should().BeTrue();
        var birbir = haven.Searches.Single(search => search.Site == MarketplaceSite.BirBirCollection);
        new BirBirCaptureReader().IsAllowed(new Uri(birbir.Url)).Should().BeTrue();
        MarketplaceProfiles.Find("unknown").Should().BeNull();
    }

    [Fact]
    public void Sites_ShouldNameTheirContentSources_SoOlxShowsAsOlxAndTheOtherMarketplacesKeepTheirNames()
    {
        MarketplaceSite.Olx.Name.Should().Be("OLX");
        MarketplaceSite.Olx.ContentPublisher.Should().Be("OLX");
        MarketplaceSite.BirBir.Name.Should().Be("BirBir");
        MarketplaceSite.Joymee.Name.Should().Be("Joymee");
    }

    [Theory]
    [InlineData(PostType.Listing, true)]
    [InlineData(PostType.Event, false)]
    [InlineData(PostType.Other, false)]
    public void ListingFilter_ShouldPassListingsOnly(PostType kind, bool expected)
    {
        var envelope = new PostEnvelope
        {
            Type = kind, Title = "2-room flat", Extraction = new() { NormVersion = "test@1", RulesVersion = "test@1" },
        };

        new MarketplaceListingFilter().IsMatch(envelope).Should().Be(expected);
    }
}
