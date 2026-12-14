using AwesomeAssertions;
using Microsoft.Extensions.Time.Testing;
using WoD.Sdk.Beta.Be.Eca.ContentPackages.Models;
using WoD.Sdk.Beta.Be.Eca.ContentSourceCategories.Entities;
using WoD.Sdk.Beta.Be.Eca.ContentSourceCategories.Services;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Entities;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Enums;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Models;
using WoD.Sdk.Beta.Be.Omd.Organizations.Models;
using WoD.Sdk.Beta.Be.Platforms.Enums;
using static Eca.Registration.Tests.Unit.SyncSamples;

namespace Eca.Registration.Tests.Unit;

/// <summary>The category sync's plan: a row per routed member, route updates, no deletes and the empty plan.</summary>
public sealed class ContentSourceCategorySyncServiceTests
{
    private static readonly ContentSourceKey Key = new("market_website");
    private readonly MemoryContentSourceRepository sources = new();
    private readonly MemoryContentSourceCategoryRepository store = new();
    private readonly ContentSourceEntity source = new()
    {
        Id = Guid.CreateVersion7(), Key = Key, ContentPublisherId = Guid.CreateVersion7(), ContentPublisherKey = new OrganizationKey("market"),
        Name = "Market website", PlatformInstanceType = PlatformInstanceType.Other, Url = new Uri("https://market.example/"),
        ReadMethod = ContentSourceReadMethod.Page, IsRegistered = true,
    };

    public ContentSourceCategorySyncServiceTests() => sources.Rows.Add(source);

    [Fact]
    public async Task PlanAsync_ShouldAddARowPerMember_WhenTheStoreHoldsNone()
    {
        var plan = await Sync().PlanAsync();

        plan.Added.Cast<ContentSourceCategoryEntity<SyncCategoryType>>().Select(row => row.External)
            .Should().BeEquivalentTo([SyncCategoryType.Stalls, SyncCategoryType.Fruit]);
        plan.Added.Should().OnlyContain(row => row.ContentSourceId == source.Id);
    }

    [Fact]
    public async Task PlanAsync_ShouldUpdateTheRoute_WhenItChanged()
    {
        var stale = new ContentSourceCategoryEntity<SyncCategoryType>(source, SyncCategoryType.Fruit) { Route = "/old-fruit/" };
        store.Rows.AddRange([new ContentSourceCategoryEntity<SyncCategoryType>(source, SyncCategoryType.Stalls), stale]);

        var plan = await Sync().PlanAsync();

        plan.Updated.Should().ContainSingle().Which.Should().Match<ContentSourceCategoryEntity>(row => row.Id == stale.Id && row.Route == "/fruit/");
        plan.Added.Should().BeEmpty();
    }

    [Fact]
    public async Task PlanAsync_ShouldBeEmpty_WhenEveryMemberIsStored()
    {
        store.Rows.AddRange([new ContentSourceCategoryEntity<SyncCategoryType>(source, SyncCategoryType.Stalls),
            new ContentSourceCategoryEntity<SyncCategoryType>(source, SyncCategoryType.Fruit)]);

        var plan = await Sync().PlanAsync();

        plan.IsEmpty.Should().BeTrue();
    }

    [Fact]
    public async Task PlanAsync_ShouldSkipABinding_WhenItsSourceIsNotStored()
    {
        sources.Rows.Clear();

        (await Sync().PlanAsync()).IsEmpty.Should().BeTrue();
    }

    private ContentSourceCategorySyncService Sync() =>
        new([Package([], [], [ContentSourceCategoryBinding.Of<SyncCategoryType>(Key)])], sources, store, new FakeTimeProvider(Now));
}
