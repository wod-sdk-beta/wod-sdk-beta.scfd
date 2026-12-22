using AwesomeAssertions;
using Microsoft.Extensions.Time.Testing;
using WoD.Sdk.Beta.Be.Data.Abstractions;
using WoD.Sdk.Beta.Be.Eca.ContentPackages.Models;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Enums;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Models;
using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Omd.Organizations.Models;
using WoD.Sdk.Beta.Be.Platforms.Enums;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentPackages.Enums;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentPackages.Errors;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentSourceCategories.Entities;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentSourceCategories.Models;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentSourceCategories.Services;
using WoD.Sdk.Beta.Be.Scfd.Module.Sources.Entities;

namespace Scfd.Tests.Unit.ContentPackages;

/// <summary>The category sync: a row per routed member under the accepted source, route updates, no deletes.</summary>
public sealed class ContentSourceCategorySyncServiceTests
{
    private static readonly ContentSourceKey Key = new("market_website");
    private readonly MemoryContentSourceCategoryRepository store = new() { Clock = new FakeTimeProvider(SyncSamples.Now) };
    private readonly ContentSourceEntity source = new()
    {
        Id = Guid.CreateVersion7(), Key = Key, ContentPublisherId = Guid.CreateVersion7(), ContentPublisherKey = new OrganizationKey("market"),
        Name = "Market website", PlatformInstanceType = PlatformInstanceType.Other, Url = new Uri("https://market.example/"),
        ReadMethod = ContentSourceReadMethod.Page, IsRegistered = true,
    };

    [Fact]
    public void Plan_ShouldProposeARowPerRoutedMember_UnderTheAcceptedSourcesStoredId()
    {
        var storedId = Guid.CreateVersion7();

        var plan = Planned(Sync().Plan([Binding()], new Dictionary<ContentSourceKey, ContentSourceEntity> { [Key] = source with { Id = storedId } }));

        plan.Inputs.Cast<ContentSourceCategoryEntity<SyncCategoryType>>().Select(row => row.External)
            .Should().BeEquivalentTo([SyncCategoryType.Stalls, SyncCategoryType.Fruit]);
        plan.Inputs.Should().OnlyContain(row => row.ContentSourceId == storedId && row.ContentSourceKey == Key);
    }

    [Fact]
    public void Plan_ShouldFailAtTheCategoriesStageWithTheSourceKey_WhenTheBoundSourceIsNotAccepted()
    {
        var failed = Sync().Plan([Binding()], new Dictionary<ContentSourceKey, ContentSourceEntity>());

        var error = failed.Should().BeOfType<Result<ContentSourceCategorySyncPlan>.Failure>().Subject.Error
            .Should().BeOfType<ContentPackageSyncError>().Subject;
        error.StageType.Should().Be(ContentPackageSyncStageType.Categories);
        error.ContentSourceKey.Should().Be(Key);
        error.Type.Should().Be(AppErrorType.Conflict);
        error.Cause.Should().NotBeNull();
    }

    [Fact]
    public void Plan_ShouldPlanNothing_WhenNoBindingIsDeclared()
    {
        Planned(Sync().Plan([], new Dictionary<ContentSourceKey, ContentSourceEntity> { [Key] = source })).Inputs.Should().BeEmpty();
    }

    [Fact]
    public void Plan_ShouldProposeRowsForEveryBinding_WhenTwoSourcesAreBound()
    {
        var otherKey = new ContentSourceKey("other_website");
        var sources = Accepted();
        sources[otherKey] = source with { Id = Guid.CreateVersion7(), Key = otherKey };

        var plan = Planned(Sync().Plan([Binding(), ContentSourceCategoryBinding.Of<SyncCategoryType>(otherKey)], sources));

        plan.Inputs.Select(row => row.ContentSourceKey).Should().Equal(Key, Key, otherKey, otherKey);
    }

    [Fact]
    public void Plan_ShouldKeepTheMemberOrder_WhenTheEnumDeclaresSeveralMembers()
    {
        var plan = Planned(Sync().Plan([Binding()], Accepted()));

        plan.Inputs.Cast<ContentSourceCategoryEntity<SyncCategoryType>>().Select(row => row.External)
            .Should().Equal(SyncCategoryType.Stalls, SyncCategoryType.Fruit);
    }

    [Fact]
    public async Task ApplyAsync_ShouldCountARowPerMemberAsAdded_WhenTheStoreHoldsNone()
    {
        var plan = Planned(Sync().Plan([Binding()], Accepted()));

        var outcome = Applied(await Sync().ApplyAsync(plan));

        outcome.Added.Should().Be(2);
        outcome.Updated.Should().Be(0);
        store.Rows.Should().HaveCount(2);
    }

    [Fact]
    public async Task ApplyAsync_ShouldCountAndStoreTheRoute_WhenItChanged_KeepingTheRowId()
    {
        var stale = new ContentSourceCategoryEntity<SyncCategoryType>(source, SyncCategoryType.Fruit) { Route = "/old-fruit/" };
        store.Rows.AddRange([new ContentSourceCategoryEntity<SyncCategoryType>(source, SyncCategoryType.Stalls), stale]);
        var plan = Planned(Sync().Plan([Binding()], Accepted()));

        var outcome = Applied(await Sync().ApplyAsync(plan));

        outcome.Updated.Should().Be(1);
        outcome.Added.Should().Be(0);
        store.Rows.Single(row => row.Id == stale.Id).Route.Should().Be("/fruit/");
    }

    [Fact]
    public async Task ApplyAsync_ShouldCountNothingAndWriteNothing_WhenEveryMemberIsStoredUnchanged()
    {
        store.Rows.AddRange([new ContentSourceCategoryEntity<SyncCategoryType>(source, SyncCategoryType.Stalls),
            new ContentSourceCategoryEntity<SyncCategoryType>(source, SyncCategoryType.Fruit)]);
        var plan = Planned(Sync().Plan([Binding()], Accepted()));

        var outcome = Applied(await Sync().ApplyAsync(plan));

        (outcome.Added + outcome.Updated).Should().Be(0);
        store.Writes.Should().Be(0);
    }

    [Fact]
    public async Task ApplyAsync_ShouldFailAtTheCategoriesStageWithTheSourceKey_WhenARowIsRejected()
    {
        var plan = new ContentSourceCategorySyncPlan
        {
            Inputs = [new ContentSourceCategoryEntity<SyncCategoryType>(source, SyncCategoryType.Stalls) { Route = string.Empty }],
        };

        var failed = await Sync().ApplyAsync(plan);

        var error = failed.Should().BeOfType<Result<ContentSourceCategorySyncOutcome>.Failure>().Subject.Error
            .Should().BeOfType<ContentPackageSyncError>().Subject;
        error.StageType.Should().Be(ContentPackageSyncStageType.Categories);
        error.ContentSourceKey.Should().Be(Key);
        error.Failures.Should().ContainSingle().Which.Should().BeOfType<IndexedRangeWriteFailureModel>().Which.InputIndex.Should().Be(0);
        store.Rows.Should().BeEmpty();
    }

    [Fact]
    public async Task ApplyAsync_ShouldWriteNothing_WhenOneOfTwoRowsIsInvalid()
    {
        var plan = new ContentSourceCategorySyncPlan
        {
            Inputs =
            [
                new ContentSourceCategoryEntity<SyncCategoryType>(source, SyncCategoryType.Stalls),
                new ContentSourceCategoryEntity<SyncCategoryType>(source, SyncCategoryType.Fruit) { Route = string.Empty },
            ],
        };

        var failed = await Sync().ApplyAsync(plan);

        failed.Should().BeOfType<Result<ContentSourceCategorySyncOutcome>.Failure>();
        store.Rows.Should().BeEmpty();
    }

    [Fact]
    public async Task ApplyAsync_ShouldMakeNoCall_WhenThePlanIsEmpty()
    {
        var outcome = Applied(await Sync().ApplyAsync(new ContentSourceCategorySyncPlan()));

        (outcome.Added + outcome.Updated).Should().Be(0);
        store.Writes.Should().Be(0);
    }

    private ContentSourceCategorySyncService Sync() => new(store, new FakeTimeProvider(SyncSamples.Now));

    private static ContentSourceCategoryBinding Binding() => ContentSourceCategoryBinding.Of<SyncCategoryType>(Key);

    private Dictionary<ContentSourceKey, ContentSourceEntity> Accepted() => new() { [Key] = source };

    private static ContentSourceCategorySyncPlan Planned(Result<ContentSourceCategorySyncPlan> result) =>
        result.Should().BeOfType<Result<ContentSourceCategorySyncPlan>.Success>().Subject.Value;

    private static ContentSourceCategorySyncOutcome Applied(Result<ContentSourceCategorySyncOutcome> result) =>
        result.Should().BeOfType<Result<ContentSourceCategorySyncOutcome>.Success>().Subject.Value;
}
