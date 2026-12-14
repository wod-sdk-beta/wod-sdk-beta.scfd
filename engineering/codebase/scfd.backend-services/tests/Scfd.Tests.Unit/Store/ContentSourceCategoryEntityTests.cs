using AwesomeAssertions;
using WoD.Sdk.Beta.Be.Eca.ContentSourceCategories.Constants;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Enums;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Models;
using WoD.Sdk.Beta.Be.Foundation.Enums;
using WoD.Sdk.Beta.Be.Foundation.Identifiers;
using WoD.Sdk.Beta.Be.Omd.Organizations.Models;
using WoD.Sdk.Beta.Be.Platforms.Enums;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentSourceCategories.Entities;
using WoD.Sdk.Beta.Be.Scfd.Module.Sources.Entities;

namespace Scfd.Tests.Unit.Store;

/// <summary>The one way a category row is built: its route is its member's route, never a second value.</summary>
public sealed class ContentSourceCategoryEntityTests
{
    private static readonly ContentSourceKey StageKey = new("stage_source");

    private static readonly ContentSourceEntity Stage = new()
    {
        Id = Guid.CreateVersion7(),
        Key = StageKey,
        ContentPublisherId = Guid.CreateVersion7(),
        ContentPublisherKey = new OrganizationKey("stage_publisher"),
        Name = "Stage",
        PlatformInstanceType = PlatformInstanceType.Other,
        Url = new Uri("https://stage.example/"),
        ReadMethod = ContentSourceReadMethod.Page,
        IsRegistered = true,
    };

    [Fact]
    public void Constructor_ShouldTakeTheRouteFromTheMember_AndGiveTheRowAnId()
    {
        var concerts = new ContentSourceCategoryEntity<StageExternalType>(Stage, StageExternalType.Concerts);
        var theatre = new ContentSourceCategoryEntity<StageExternalType>(Stage, StageExternalType.Theatre);

        concerts.Should().Match<ContentSourceCategoryEntity<StageExternalType>>(row =>
            row.ContentSourceKey == StageKey && row.External == StageExternalType.Concerts && row.Route == "/concerts/");
        theatre.Route.Should().Be(EnumRoutes<StageExternalType>.Routes[StageExternalType.Theatre]);
        concerts.Id.Should().NotBeEmpty().And.NotBe(theatre.Id);
    }

    [Fact]
    public void Constructor_ShouldTakeTheSourceIdAndKey_AndLeaveTheNavigationUnset()
    {
        var row = new ContentSourceCategoryEntity<StageExternalType>(Stage, StageExternalType.Concerts);

        row.ContentSourceId.Should().Be(Stage.Id).And.NotBeEmpty();
        row.ContentSourceKey.Should().Be(Stage.Key);
        row.ContentSource.Should().BeNull();
    }

    [Fact]
    public void Constructor_ShouldRefuseAMemberWithNoRoute()
    {
        var unrouted = () => new ContentSourceCategoryEntity<StageExternalType>(Stage, StageExternalType.Unrouted);

        unrouted.Should().Throw<ArgumentException>().Which.Message.Should().Contain(nameof(StageExternalType.Unrouted));
    }

    [EnumRoutePattern(ContentSourceCategoryConstants.RoutePattern)]
    public enum StageExternalType
    {
        [EnumRoute("/concerts/")]
        Concerts = 1,

        [EnumRoute("/theatre/")]
        Theatre,

        Unrouted,
    }
}
