using AwesomeAssertions;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Enums;
using WoD.Sdk.Beta.Be.Foundation.Enums;
using WoD.Sdk.Beta.Be.Platforms.Enums;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.Scfd.Sources.Olx;
using WoD.Sdk.Beta.Be.ScfdAdapters.Afisha;
using WoD.Sdk.Beta.Be.ScfdAdapters.Module.Ocharo;
using WoD.Sdk.Beta.Be.ScfdAdapters.Olx;

namespace ScfdAdapters.Tests.Unit;

/// <summary>Pins the addresses of the sections the two active sources collect.</summary>
public sealed class ActiveSourceSectionsTests
{
    [Fact]
    public void Sections_ShouldReadTheirCategoryRouteInTashkent_WhenTheSourceIsOlx()
    {
        (string Section, OlxExternalCategoryType Category)[] expected =
        [
            ("apartments-rent", OlxExternalCategoryType.RealEstateApartmentsLongTermRent),
            ("houses-rent", OlxExternalCategoryType.RealEstateHousesLongTermRent),
            ("daily-rent", OlxExternalCategoryType.RealEstateDailyRent),
            ("apartments-sale", OlxExternalCategoryType.RealEstateApartmentsSale),
            ("houses-sale", OlxExternalCategoryType.RealEstateHousesSale),
            ("commercial-rent", OlxExternalCategoryType.RealEstateCommercialPremisesRent),
            ("commercial-sale", OlxExternalCategoryType.RealEstateCommercialPremisesSale),
        ];

        var sections = new OlxSourceAdapter().Sections(ContentSource("www.olx.uz"));

        sections.Select(section => (section.Key!, section.Url)).Should().Equal(expected.Select(item => (item.Section,
            "https://www.olx.uz" + EnumRoutes<OlxExternalCategoryType>.Routes[item.Category] + "tashkent/")));
    }

    [Fact]
    public void SelectedSections_ShouldBeOnesTheAdapterSupports_WhenTheSourceIsAfisha()
    {
        var adapter = new AfishaSourceAdapter();
        var supported = adapter.Sections(ContentSource("www.afisha.uz")).Select(section => section.Url).ToArray();

        var selected = OcharoContentSourceRegistry.Current.RegisteredRoutes(includeInstagram: false)
            .Where(route => route.Profile.Key == adapter.Key).Select(route => route.Channel.PipelineUrl).ToArray();

        selected.Should().BeEquivalentTo("https://www.afisha.uz/ru/fashion", "https://www.afisha.uz/ru/exhibitions");
        supported.Should().Contain(selected);
    }

    private static ContentSourceModel ContentSource(string host)
    {
        return new()
        {
            ContentPublisherId = Guid.CreateVersion7(),
            Id = Guid.CreateVersion7(), Key = "test_source", Name = "Test source", PlatformInstanceType = PlatformInstanceType.Other,
            Url = new Uri($"https://{host}/"), ReadMethod = ContentSourceReadMethod.Page, RobotsPolicyType = RobotsPolicyType.Obey,
            RetentionClass = "standard", CapabilityPolicy = new(), Status = ContentSourceStatus.Active,
            StateSinceUtc = DateTimeOffset.UnixEpoch, CreatedAtUtc = DateTimeOffset.UnixEpoch,
        };
    }
}
