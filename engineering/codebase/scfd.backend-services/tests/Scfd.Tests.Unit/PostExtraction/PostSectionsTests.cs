using WoD.Sdk.Beta.Be.Platforms.Enums;
using AwesomeAssertions;
using WoD.Sdk.Beta.Be.Scfd.Module.PostExtraction;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.Scfd.Sources.Enums;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Enums;

namespace Scfd.Tests.Unit.PostExtraction;

/// <summary>The section a listing prompt names: the adapter catalog's key when the address is its section.</summary>
public sealed class PostSectionsTests
{
    private const string Apartments = "https://www.olx.uz/nedvizhimost/kvartiry/arenda-dolgosrochnaya/tashkent/?search%5Border%5D=created_at%3Adesc";
    private const string Houses = "https://www.olx.uz/nedvizhimost/doma/arenda-dolgosrochnaya/tashkent/?search%5Border%5D=created_at%3Adesc";
    private const string Daily = "https://www.olx.uz/nedvizhimost/posutochno_pochasovo/tashkent/?search%5Border%5D=created_at%3Adesc";

    private static readonly ContentSourceModel ContentSource = new()
    {
        Key = "test_source", Name = "Test source", ReadMethod = ContentSourceReadMethod.Page, PlatformInstanceType = PlatformInstanceType.Other, Url = new Uri("https://example.com/"),
        ContentPublisherId = Guid.CreateVersion7(),
        Id = Guid.NewGuid(),
        IsAiAllowed = true, RobotsPolicyType = RobotsPolicyType.Obey,
        RetentionClass = "default", CapabilityPolicy = new(), Status = default,
        StateSinceUtc = DateTimeOffset.UnixEpoch, CreatedAtUtc = DateTimeOffset.UnixEpoch,
    };

    [Theory]
    [InlineData(Apartments, "apartments-rent")]
    [InlineData(Houses, "houses-rent")]
    [InlineData(Daily, "daily-rent")]
    [InlineData("https://olx.uz/nedvizhimost/posutochno_pochasovo/tashkent/?search%5Border%5D=created_at%3Adesc", "daily-rent")]
    [InlineData("https://www.olx.uz/nedvizhimost/posutochno_pochasovo/tashkent/?search%5Border%5D=created_at%3Adesc&page=2", null)]
    [InlineData("https://www.olx.uz/nedvizhimost/kvartiry/prodazha/tashkent/", null)]
    [InlineData("https://other.example/nedvizhimost/posutochno_pochasovo/tashkent/?search%5Border%5D=created_at%3Adesc", null)]
    [InlineData("not an address", null)]
    public void Key_ShouldNameTheCatalogSectionWhoseAddressThePipelineHas(string address, string? expected)
    {
        PostSections.Key(new Catalog(), ContentSource, address).Should().Be(expected);
    }

    [Fact]
    public void Key_ShouldBeNone_WithoutACatalog()
    {
        PostSections.Key(null, ContentSource, Apartments).Should().BeNull();
    }

    [Theory]
    [InlineData("https://www.olx.uz/a/b/", "https://olx.uz/a/b", true)]
    [InlineData("https://www.olx.uz/a/b?x=1", "https://www.olx.uz/a/b?x=2", false)]
    [InlineData("https://www.olx.uz/a/b", null, false)]
    public void SameSection_ShouldIgnoreWwwAndATrailingSlash_ButNotThePathOrQuery(string expected, string? actual, bool same)
    {
        ContentSourceQuerySections.IsSameSection(expected, actual).Should().Be(same);
    }

    private sealed class Catalog : IContentSourceSectionCatalog
    {
        public IReadOnlyList<ContentSourceSectionDefinition> Sections(ContentSourceModel source) =>
        [
            new("Tashkent long-term apartments", Apartments, "und") { Key = "apartments-rent", IsRestrictedToPath = false, ShouldRegisterPassivePipeline = false },
            new("Tashkent long-term houses", Houses, "und") { Key = "houses-rent", IsRestrictedToPath = false, ShouldRegisterPassivePipeline = false },
            new("Tashkent daily rentals", Daily, "und") { Key = "daily-rent", IsRestrictedToPath = false, ShouldRegisterPassivePipeline = false },
        ];
    }
}
