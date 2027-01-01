using AwesomeAssertions;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.ScfdAdapters.Afisha;
using WoD.Sdk.Beta.Be.ScfdAdapters.BirBir;
using WoD.Sdk.Beta.Be.ScfdAdapters.Joymee;
using WoD.Sdk.Beta.Be.ScfdAdapters.Olx;
using WoD.Sdk.Beta.Be.Scfd.Sources.Olx;
using WoD.Sdk.Beta.Be.Platforms.Enums;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Enums;

namespace ScfdAdapters.Tests.Unit.Sources.Olx;

/// <summary>Pins which sections declare the tags their posts carry: OLX catalogs, Joymee and BirBir rentals.</summary>
public sealed class OlxSectionImpliedTagsTests
{
    [Fact]
    public void Sections_ShouldImplyAListingAndTheMostSpecificRealEstateNodeThatExists()
    {
        var sections = new OlxSourceAdapter().Sections(ContentSource("www.olx.uz")).ToDictionary(section => section.Key!);

        sections.Keys.Should().Equal("apartments-rent", "houses-rent", "daily-rent",
            "apartments-sale", "houses-sale", "commercial-rent", "commercial-sale");
        sections["apartments-rent"].ImpliedTags.Should().Be(new SectionImpliedTags("listing", "real-estate/apartments"));
        sections["houses-rent"].ImpliedTags.Should().Be(new SectionImpliedTags("listing", "real-estate/houses"));
        sections["daily-rent"].ImpliedTags.Should().Be(new SectionImpliedTags("listing", "real-estate/real-estate-renting-and-leasing"),
            "the daily rentals cover flats, houses and rooms alike, so the node is the rent one");
        sections["apartments-sale"].ImpliedTags.Should().Be(new SectionImpliedTags("listing", "real-estate/apartments"));
        sections["houses-sale"].ImpliedTags.Should().Be(new SectionImpliedTags("listing", "real-estate/houses"));
        sections["commercial-rent"].ImpliedTags.Should().Be(new SectionImpliedTags("listing", "real-estate/real-estate-renting-and-leasing"));
        sections["commercial-sale"].ImpliedTags.Should().Be(new SectionImpliedTags("listing", "real-estate/real-estate-buying-and-selling"));
        var reader = new OlxCaptureReader();
        sections.Values.Should().OnlyContain(section => reader.IsAllowed(new Uri(section.Url)));
    }

    [Fact]
    public void Sections_OfJoymeeAndBirBir_ShouldImplyTheSameListingAndApartmentsNodeAsOlxApartments()
    {
        var joymee = new JoymeeSourceAdapter().Sections(ContentSource("api.joymee.uz")).Should().ContainSingle().Subject;
        var birbir = new BirBirSourceAdapter().Sections(ContentSource("birbir.uz")).Should().ContainSingle().Subject;

        joymee.Key.Should().Be("apartments-rent");
        joymee.ImpliedTags.Should().Be(new SectionImpliedTags("listing", "real-estate/apartments"));
        birbir.Key.Should().Be("apartments-rent");
        birbir.ImpliedTags.Should().Be(new SectionImpliedTags("listing", "real-estate/apartments"));
    }

    [Fact]
    public void Sections_OfOtherReaders_ShouldImplyNothing_SoTheirPostsKeepTheModelPath()
    {
        new AfishaSourceAdapter().Sections(ContentSource("afisha.uz")).Should().OnlyContain(section => section.ImpliedTags == null);
    }

    private static ContentSourceModel ContentSource(string handle)
    {
        return new()
        {
            ContentPublisherId = Guid.CreateVersion7(),
            Id = Guid.NewGuid(), Key = "test_source", Name = "Test source", PlatformInstanceType = PlatformInstanceType.Other, Url = new Uri($"https://{handle}/"), ReadMethod = ContentSourceReadMethod.Sitemap,
            RobotsPolicyType = RobotsPolicyType.Obey,
            RetentionClass = "standard", CapabilityPolicy = new(),
            Status = ContentSourceStatus.Active, StateSinceUtc = DateTimeOffset.UnixEpoch, CreatedAtUtc = DateTimeOffset.UnixEpoch,
        };
    }
}
