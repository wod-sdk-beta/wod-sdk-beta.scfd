using AwesomeAssertions;
using Microsoft.Extensions.Time.Testing;
using WoD.Sdk.Beta.Be.Data.Abstractions;
using WoD.Sdk.Beta.Be.Eca.ContentPackages.Models;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Enums;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Models;
using WoD.Sdk.Beta.Be.Foundation.Enums;
using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Foundation.Time;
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
    private readonly MemoryContentSourceCategoryRepository _store = new() { Clock = new FakeTimeProvider(SyncSamples.Now) };
    private readonly ContentSourceEntity _source = new()
    {
        Id = Guid.CreateVersion7(), Key = Key, ContentPublisherId = Guid.CreateVersion7(), ContentPublisherKey = new OrganizationKey("market"),
        Name = "Market website", PlatformInstanceType = PlatformInstanceType.Other, Url = new Uri("https://market.example/"),
        ReadMethod = ContentSourceReadMethod.Page,
    };

    [Fact]
    public async Task SyncAsync_ShouldStoreARowPerRoutedMember_UnderTheAcceptedSourcesStoredId()
    {
        var storedId = Guid.CreateVersion7();

        Applied(await Sync().SyncAsync([Binding()], new Dictionary<ContentSourceKey, ContentSourceEntity> { [Key] = _source with { Id = storedId } }));

        _store.Rows.Cast<ContentSourceCategoryEntity<SyncCategoryType>>().Select(row => row.External)
            .Should().BeEquivalentTo([SyncCategoryType.Stalls, SyncCategoryType.Fruit]);
        _store.Rows.Should().OnlyContain(row => row.ContentSourceId == storedId && row.ContentSourceKey == Key);
    }

    [Fact]
    public async Task SyncAsync_ShouldFailAtTheCategoriesStageBeforeAnyWrite_WhenOneBoundSourceIsNotAccepted()
    {
        var missing = new ContentSourceKey("missing_website");

        var failed = await Sync().SyncAsync([Binding(), ContentSourceCategoryBinding.Of<SyncCategoryType>(missing, "market_categories")], Accepted());

        var error = Failed(failed);
        error.StageType.Should().Be(ContentPackageSyncStageType.Categories);
        error.ContentSourceKey.Should().Be(missing);
        error.Type.Should().Be(AppErrorType.Conflict);
        error.Cause.Should().NotBeNull();
        _store.Rows.Should().BeEmpty();
    }

    [Fact]
    public async Task SyncAsync_ShouldStoreRowsForEveryBinding_WhenTwoSourcesAreBound()
    {
        var otherKey = new ContentSourceKey("other_website");
        var sources = Accepted();
        sources[otherKey] = _source with { Id = Guid.CreateVersion7(), Key = otherKey };

        Applied(await Sync().SyncAsync([Binding(), ContentSourceCategoryBinding.Of<SyncCategoryType>(otherKey, "market_categories")], sources));

        _store.Rows.Select(row => row.ContentSourceKey).Should().Equal(Key, Key, otherKey, otherKey);
    }

    [Fact]
    public async Task SyncAsync_ShouldKeepTheMemberOrder_WhenTheEnumDeclaresSeveralMembers()
    {
        Applied(await Sync().SyncAsync([Binding()], Accepted()));

        _store.Rows.Cast<ContentSourceCategoryEntity<SyncCategoryType>>().Select(row => row.External)
            .Should().Equal(SyncCategoryType.Stalls, SyncCategoryType.Fruit);
    }

    [Fact]
    public async Task SyncAsync_ShouldCountARowPerMemberAsAdded_WhenTheStoreHoldsNone()
    {
        var outcome = Applied(await Sync().SyncAsync([Binding()], Accepted()));

        outcome.Added.Should().Be(2);
        outcome.Updated.Should().Be(0);
        _store.Rows.Should().HaveCount(2);
    }

    [Fact]
    public async Task SyncAsync_ShouldGiveEachNewRowAnIdOfTheClocksTime()
    {
        Applied(await Sync().SyncAsync([Binding()], Accepted()));

        // A version 7 id leads with its Unix time in milliseconds, twelve hex digits.
        _store.Rows.Select(row => Convert.ToInt64(row.Id.ToString("N")[..12], 16))
            .Should().Equal(SyncSamples.Now.ToUnixTimeMilliseconds(), SyncSamples.Now.ToUnixTimeMilliseconds());
    }

    [Fact]
    public async Task SyncAsync_ShouldCountAndStoreTheRoute_WhenItChanged_KeepingTheRowId()
    {
        var stale = Stored(SyncCategoryType.Fruit) with { Route = "/old-fruit/" };
        _store.Rows.AddRange([Stored(SyncCategoryType.Stalls), stale]);

        var outcome = Applied(await Sync().SyncAsync([Binding()], Accepted()));

        outcome.Updated.Should().Be(1);
        outcome.Added.Should().Be(0);
        _store.Rows.Single(row => row.Id == stale.Id).Route.Should().Be("/fruit/");
    }

    [Fact]
    public async Task SyncAsync_ShouldClearTheStoredRouteOfAMemberThatLostIt_AndLeaveARetiredMembersRoute()
    {
        var lost = ContentSourceCategoryEntity<LostCategoryType>.AsDeclared(Guid.CreateVersion7(), _source, LostCategoryType.Lost) with { Route = "/lost/" };
        var gone = ContentSourceCategoryEntity<LostCategoryType>.AsDeclared(Guid.CreateVersion7(), _source, LostCategoryType.Gone) with { Route = "/gone/" };
        _store.Rows.AddRange([lost, gone]);

        var outcome = Applied(await Sync().SyncAsync([ContentSourceCategoryBinding.Of<LostCategoryType>(Key, "market_categories")], Accepted()));

        outcome.Updated.Should().Be(1);
        outcome.Added.Should().Be(0);
        _store.Rows.Select(row => row.Route).Should().Equal(null, "/gone/");
    }

    [Fact]
    public async Task SyncAsync_ShouldCountNothingAndWriteNothing_WhenEveryMemberIsStoredUnchanged()
    {
        _store.Rows.AddRange([Stored(SyncCategoryType.Stalls), Stored(SyncCategoryType.Fruit)]);

        var outcome = Applied(await Sync().SyncAsync([Binding()], Accepted()));

        (outcome.Added + outcome.Updated).Should().Be(0);
        _store.Writes.Should().Be(0);
    }

    [Fact]
    public async Task SyncAsync_ShouldFailAtTheCategoriesStageWithTheRejectedRowsSourceKey_WhenARowIsRejected()
    {
        var invalid = new ContentSourceKey("Invalid-key");
        var sources = Accepted();
        sources[invalid] = _source with { Id = Guid.CreateVersion7(), Key = invalid };

        var failed = await Sync().SyncAsync([Binding(), ContentSourceCategoryBinding.Of<SyncCategoryType>(invalid, "market_categories")], sources);

        var error = Failed(failed);
        error.StageType.Should().Be(ContentPackageSyncStageType.Categories);
        error.ContentSourceKey.Should().Be(invalid, "the key is the first rejected row's, not the first row's");
        error.Failures.Cast<IndexedRangeWriteFailureModel>().Select(failure => failure.InputIndex).Should().Equal(2, 3);
        _store.Rows.Should().BeEmpty();
    }

    [Fact]
    public async Task SyncAsync_ShouldWriteNothing_WhenOneOfTwoRowsConflicts()
    {
        var elsewhere = _source with { Id = Guid.CreateVersion7() };
        var held = new ContentSourceCategoryEntity<SyncCategoryType>(Guid.CreateVersion7(), elsewhere, SyncCategoryType.Fruit);
        _store.Rows.Add(held);

        var failed = await Sync().SyncAsync([Binding()], Accepted());

        Failed(failed).Failures.Should().ContainSingle().Which.Should().BeOfType<IndexedRangeWriteFailureModel>().Which.InputIndex.Should().Be(1);
        _store.Rows.Should().ContainSingle().Which.Should().Be(held);
    }

    [Fact]
    public async Task SyncAsync_ShouldMakeNoCall_WhenNoBindingIsDeclared()
    {
        var outcome = Applied(await Sync().SyncAsync([], Accepted()));

        (outcome.Added + outcome.Updated).Should().Be(0);
        _store.UpsertCalls.Should().BeEmpty();
    }

    private enum LostCategoryType
    {
        Lost,

        [Retired]
        Gone,
    }

    // A row as an earlier sync left it.
    private ContentSourceCategoryEntity<SyncCategoryType> Stored(SyncCategoryType member)
    {
        return new(Guid.CreateVersion7(), _source, member) { CategorySetKey = "market_categories" };
    }

    private ContentSourceCategorySyncService Sync()
    {
        return new(_store, new UtcClock(new FakeTimeProvider(SyncSamples.Now)));
    }

    private static ContentSourceCategoryBinding Binding()
    {
        return ContentSourceCategoryBinding.Of<SyncCategoryType>(Key, "market_categories");
    }

    private Dictionary<ContentSourceKey, ContentSourceEntity> Accepted()
    {
        return new() { [Key] = _source };
    }

    private static ContentPackageSyncError Failed(Result<ContentSourceCategorySyncOutcome> result)
    {
        return result.Should().BeOfType<Result<ContentSourceCategorySyncOutcome>.Failure>().Subject.Error
            .Should().BeOfType<ContentPackageSyncError>().Subject;
    }

    private static ContentSourceCategorySyncOutcome Applied(Result<ContentSourceCategorySyncOutcome> result)
    {
        return result.Should().BeOfType<Result<ContentSourceCategorySyncOutcome>.Success>().Subject.Value;
    }
}
