using AwesomeAssertions;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources;
using WoW.Two.Sdk.Beta.Be.ScfdAdapters.Afisha;
using WoW.Two.Sdk.Beta.Be.ScfdAdapters.BirBir;
using WoW.Two.Sdk.Beta.Be.ScfdAdapters.Joymee;
using WoW.Two.Sdk.Beta.Be.ScfdAdapters.Olx;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.Olx;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostSources.Enums;

namespace ScfdAdapters.Tests.Unit.Sources.Olx;

/// <summary>Pins which sections declare the tags their posts already carry: OLX's catalogs and the Joymee and BirBir
/// apartment rentals, and no other reader's.</summary>
public sealed class OlxSectionImpliedTagsTests
{
    [Fact]
    public void Sections_ShouldImplyAListingAndTheMostSpecificRealEstateNodeThatExists()
    {
        var sections = new OlxSourceAdapter().Sections(PostSource("www.olx.uz")).ToDictionary(section => section.Key!);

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
        sections.Values.Should().OnlyContain(section => !section.ShouldRegisterPassivePipeline && reader.IsAllowed(new Uri(section.Url)));
    }

    [Fact]
    public void Sections_OfJoymeeAndBirBir_ShouldImplyTheSameListingAndApartmentsNodeAsOlxApartments()
    {
        var joymee = new JoymeeSourceAdapter().Sections(PostSource("api.joymee.uz")).Should().ContainSingle().Subject;
        var birbir = new BirBirSourceAdapter().Sections(PostSource("birbir.uz")).Should().ContainSingle().Subject;

        joymee.Key.Should().Be("apartments-rent");
        joymee.ImpliedTags.Should().Be(new SectionImpliedTags("listing", "real-estate/apartments"));
        birbir.Key.Should().Be("apartments-rent");
        birbir.ImpliedTags.Should().Be(new SectionImpliedTags("listing", "real-estate/apartments"));
    }

    [Fact]
    public void Sections_OfOtherReaders_ShouldImplyNothing_SoTheirPostsKeepTheModelPath()
    {
        new AfishaSourceAdapter().Sections(PostSource("afisha.uz")).Should().OnlyContain(section => section.ImpliedTags == null);
    }

    private static PostSourceModel PostSource(string handle) => new()
    {
        PostPublisherId = Guid.CreateVersion7(),
        Id = Guid.NewGuid(), Key = "test_source", Name = "Test source", Type = PostSourceType.Web, Url = new Uri($"https://{handle}/"), ReadMethod = PostSourceReadMethod.Sitemap,
        Permission = PostSourcePermission.Open, RobotsPolicyType = RobotsPolicyType.Obey,
        RetentionClass = "standard", CapabilityPolicy = new(),
        Status = PostSourceStatus.Active, StateSinceUtc = DateTimeOffset.UnixEpoch, CreatedAtUtc = DateTimeOffset.UnixEpoch,
    };
}
