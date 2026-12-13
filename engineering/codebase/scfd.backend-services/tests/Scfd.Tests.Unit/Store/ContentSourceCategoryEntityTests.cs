using AwesomeAssertions;
using WoD.Sdk.Beta.Be.Eca.ContentSourceCategories.Constants;
using WoD.Sdk.Beta.Be.Eca.ContentSourceCategories.Entities;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Models;
using WoD.Sdk.Beta.Be.Foundation.Enums;

namespace Scfd.Tests.Unit.Store;

/// <summary>The one way a category row is built: its route is its member's route, never a second value.</summary>
public sealed class ContentSourceCategoryEntityTests
{
    private static readonly ContentSourceKey StageKey = new("stage_source");

    [Fact]
    public void Constructor_ShouldTakeTheRouteFromTheMember_AndGiveTheRowAnId()
    {
        var concerts = new ContentSourceCategoryEntity<StageExternalType>(StageKey, StageExternalType.Concerts);
        var theatre = new ContentSourceCategoryEntity<StageExternalType>(StageKey, StageExternalType.Theatre);

        concerts.Should().Match<ContentSourceCategoryEntity<StageExternalType>>(row =>
            row.ContentSourceKey == StageKey && row.External == StageExternalType.Concerts && row.Route == "/concerts/");
        theatre.Route.Should().Be(EnumRoutes<StageExternalType>.Routes[StageExternalType.Theatre]);
        concerts.Id.Should().NotBeEmpty().And.NotBe(theatre.Id);
    }

    [Fact]
    public void Constructor_ShouldRefuseAMemberWithNoRoute()
    {
        var unrouted = () => new ContentSourceCategoryEntity<StageExternalType>(StageKey, StageExternalType.Unrouted);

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
