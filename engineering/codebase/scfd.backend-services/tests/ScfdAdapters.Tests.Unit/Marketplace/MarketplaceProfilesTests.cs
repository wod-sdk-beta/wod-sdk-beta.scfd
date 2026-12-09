using AwesomeAssertions;
using WoW.Two.Sdk.Beta.Be.Foundation.Validation;
using WoW.Two.Sdk.Beta.Be.Scfd.Extraction;
using WoW.Two.Sdk.Beta.Be.Scfd.Pipelines;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostPublishers.Constants;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostSources.Enums;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostSources.Models;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostSources.Validators;
using WoW.Two.Sdk.Beta.Be.ScfdAdapters.BirBir;
using WoW.Two.Sdk.Beta.Be.ScfdAdapters.Joymee;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.Olx;
using WoW.Two.Sdk.Beta.Be.ScfdAdapters.Module.Marketplace;

namespace ScfdAdapters.Tests.Unit.Marketplace;

public sealed class MarketplaceProfilesTests
{
    /// <summary>A post publisher always has a description, so every marketplace site states one the publisher column holds.</summary>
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
            && site.Description.Length <= PostPublisherConstants.MaxDescriptionLength);
    }

    /// <summary>A marketplace source is keyed by its site's publisher key and <c>_website</c>, which the source validator accepts.</summary>
    [Fact]
    public void Sites_ShouldYieldWebsiteSourceKeysTheValidatorAccepts()
    {
        IValidator<PostSourceSpec> validator = new FluentValidationAdapter<PostSourceSpec>([new PostSourceSpecValidator()]);

        foreach (MarketplaceSite site in MarketplaceProfiles.All.SelectMany(profile => profile.Searches).Select(search => search.Site).Distinct())
        {
            var spec = MarketplaceProvisioner.SpecOf(site);

            validator.Validate(spec).Should().BeNull($"site '{site.Key}' yields a valid source specification");
            PostSourceFamily expectedFamily = site.IsImportOnly ? PostSourceFamily.Manual
                : site == MarketplaceSite.Joymee || site == MarketplaceSite.Uybor ? PostSourceFamily.Api
                : PostSourceFamily.Page;

            PostSourceSpecLegacy.FamilyOf(spec, MarketplaceProvisioner.PermissionOf(site))
                .Should().Be(expectedFamily, $"site '{site.Key}' stores the family its read method maps to");
            MarketplaceProvisioner.FamilyOf(site).Should().Be(expectedFamily, $"site '{site.Key}' keeps its stored family");
            PostSourceSpecLegacy.HandleOf(spec).Should().Be(site.Handle, $"site '{site.Key}' keeps its stored handle");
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
            url.IdnHost.Should().Be(search.Site.Handle, search.Key);

            if (search.Site != MarketplaceSite.Olx)
                continue;

            reader.IsAllowed(url).Should().BeTrue(search.Key);
            Uri.UnescapeDataString(url.Query).Should().Be("?search[order]=created_at:desc", search.Key);
        }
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
    public void Sites_ShouldNameTheirPostSources_SoOlxShowsAsOlxAndTheOtherMarketplacesKeepTheirNames()
    {
        MarketplaceSite.Olx.Name.Should().Be("OLX");
        MarketplaceSite.Olx.PostPublisher.Should().Be("OLX");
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
