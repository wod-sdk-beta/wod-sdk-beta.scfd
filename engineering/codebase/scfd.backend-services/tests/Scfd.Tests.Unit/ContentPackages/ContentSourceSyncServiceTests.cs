using AwesomeAssertions;
using Microsoft.Extensions.Time.Testing;
using WoD.Sdk.Beta.Be.Data.Abstractions;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Enums;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Models;
using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Omd.Organizations.Models;
using WoD.Sdk.Beta.Be.Platforms.Enums;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentPackages.Enums;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentPackages.Errors;
using WoD.Sdk.Beta.Be.Scfd.Module.Sources.Entities;
using WoD.Sdk.Beta.Be.Scfd.Module.Sources.Models;
using WoD.Sdk.Beta.Be.Scfd.Module.Sources.Services;

namespace Scfd.Tests.Unit.ContentPackages;

/// <summary>The source sync: parents from the accepted map, absence writes nothing, ids come from the store.</summary>
public sealed class ContentSourceSyncServiceTests
{
    private static readonly OrganizationKey Market = new("market");
    private readonly MemoryContentSourceRepository store = new() { Clock = new FakeTimeProvider(SyncSamples.Now) };
    private readonly Guid acceptedPublisherId = Guid.CreateVersion7();

    [Fact]
    public async Task PlanAsync_ShouldProposeEveryDeclaredSourceUnderTheAcceptedPublisherId_AndWriteNothing()
    {
        var plan = Planned(await Sync().PlanAsync([SyncSamples.Source("market_website", "market"), SyncSamples.Source("market_blog", "market",
            url: "https://blog.example/")], Publishers()));

        plan.Inputs.Select(row => row.Key.Value).Should().Equal("market_website", "market_blog");
        plan.Inputs.Should().OnlyContain(row => row.ContentPublisherId == acceptedPublisherId && row.ContentPublisherKey == Market && row.IsRegistered);
        store.Writes.Should().Be(0);
    }

    [Fact]
    public async Task PlanAsync_ShouldTakeTheParentFromTheAcceptedMap_NotFromAStoredRow()
    {
        var stored = Stored("market_website", publisherId: Guid.CreateVersion7());

        var plan = Planned(await Sync().PlanAsync([SyncSamples.Source("market_website", "market")], Publishers()));

        plan.Inputs.Single().ContentPublisherId.Should().Be(acceptedPublisherId).And.NotBe(stored.ContentPublisherId);
    }

    [Fact]
    public async Task PlanAsync_ShouldFailAtTheSourcesStage_WhenThePublisherIsNotAccepted()
    {
        var failed = await Sync().PlanAsync([SyncSamples.Source("market_website", "market")], new Dictionary<OrganizationKey, Guid>());

        var error = failed.Should().BeOfType<Result<ContentSourceSyncPlan>.Failure>().Subject.Error
            .Should().BeOfType<ContentPackageSyncError>().Subject;
        error.StageType.Should().Be(ContentPackageSyncStageType.Sources);
        error.ContentSourceKey.Should().Be(new ContentSourceKey("market_website"));
        error.ContentPublisherKey.Should().Be(Market);
        error.Type.Should().Be(AppErrorType.Conflict);
        error.Cause.Should().NotBeNull();
        error.Failures.Should().BeEmpty();
    }

    [Fact]
    public async Task PlanAsync_ShouldNameTheDeclaredKeysStoredUnregistered_AndNoOther()
    {
        Stored("market_website", isRegistered: false);
        Stored("market_blog");
        Stored("legacy_site", isRegistered: false);

        var plan = Planned(await Sync().PlanAsync([SyncSamples.Source("market_website", "market"), SyncSamples.Source("market_blog", "market",
            url: "https://blog.example/")], Publishers()));

        plan.UnregisteredKeys.Should().BeEquivalentTo([new ContentSourceKey("market_website")]);
    }

    [Fact]
    public async Task ApplyAsync_ShouldInsertANewSource_ReportItsIdAsInserted_AndAcceptItUnderThatId()
    {
        var plan = Planned(await Sync().PlanAsync([SyncSamples.Source("market_website", "market")], Publishers()));

        var outcome = Applied(await Sync().ApplyAsync(plan));

        var stored = store.Rows.Single();
        outcome.Added.Should().Be(1);
        outcome.InsertedIds.Should().Equal(stored.Id);
        outcome.Accepted[new ContentSourceKey("market_website")].Id.Should().Be(stored.Id);
    }

    [Fact]
    public async Task ApplyAsync_ShouldAcceptAnUnchangedSourceUnderItsStoredId_WithoutCountingOrWritingIt()
    {
        var row = Stored("market_website");
        var plan = Planned(await Sync().PlanAsync([SyncSamples.Source("market_website", "market")], Publishers()));
        plan.Inputs.Single().Id.Should().NotBe(row.Id, "a candidate id is only a proposal");

        var outcome = Applied(await Sync().ApplyAsync(plan));

        outcome.Accepted[row.Key].Id.Should().Be(row.Id);
        outcome.InsertedIds.Should().BeEmpty();
        (outcome.Added + outcome.Updated + outcome.Restored).Should().Be(0);
        store.Writes.Should().Be(0);
    }

    [Fact]
    public async Task ApplyAsync_ShouldCountAnOrdinaryUpdate_WhenTheNameOrReadMethodChanged()
    {
        var row = Stored("market_website");
        var plan = Planned(await Sync().PlanAsync([SyncSamples.Source("market_website", "market", name: "Renamed") with
        {
            ReadMethod = ContentSourceReadMethod.Sitemap,
        }], Publishers()));

        var outcome = Applied(await Sync().ApplyAsync(plan));

        outcome.Updated.Should().Be(1);
        outcome.Restored.Should().Be(0);
        store.Rows.Single().Should().Match<ContentSourceEntity>(next =>
            next.Id == row.Id && next.Name == "Renamed" && next.ReadMethod == ContentSourceReadMethod.Sitemap);
    }

    [Fact]
    public async Task ApplyAsync_ShouldCountOneRestoration_AndNoOrdinaryUpdate_WhenAnUnregisteredSourceReturns()
    {
        var row = Stored("market_website", isRegistered: false);
        var plan = Planned(await Sync().PlanAsync([SyncSamples.Source("market_website", "market", name: "Renamed")], Publishers()));

        var outcome = Applied(await Sync().ApplyAsync(plan));

        outcome.Restored.Should().Be(1);
        outcome.Updated.Should().Be(0);
        outcome.Accepted[row.Key].Id.Should().Be(row.Id);
        store.Rows.Single().IsRegistered.Should().BeTrue();
    }

    [Fact]
    public async Task ApplyAsync_ShouldLeaveAnAbsentSourceUntouched_AndCountItNowhere()
    {
        var gone = Stored("gone_website");
        var plan = Planned(await Sync().PlanAsync([SyncSamples.Source("market_website", "market")], Publishers()));

        var outcome = Applied(await Sync().ApplyAsync(plan));

        outcome.Added.Should().Be(1);
        (outcome.Updated + outcome.Restored).Should().Be(0);
        outcome.Accepted.Keys.Should().BeEquivalentTo([new ContentSourceKey("market_website")]);
        store.Rows.Single(row => row.Key == gone.Key).Should().Be(gone);
    }

    [Fact]
    public async Task ApplyAsync_ShouldFailAtTheSourcesStageWithTheSourceKey_WhenTheUrlChanged_AndWriteNothing()
    {
        Stored("market_website");
        var plan = Planned(await Sync().PlanAsync([SyncSamples.Source("market_website", "market", url: "https://moved.example/", name: "Renamed")], Publishers()));

        var failed = await Sync().ApplyAsync(plan);

        var error = failed.Should().BeOfType<Result<ContentSourceSyncOutcome>.Failure>().Subject.Error
            .Should().BeOfType<ContentPackageSyncError>().Subject;
        error.StageType.Should().Be(ContentPackageSyncStageType.Sources);
        error.ContentSourceKey.Should().Be(new ContentSourceKey("market_website"));
        error.ContentPublisherKey.Should().Be(Market);
        error.Type.Should().Be(AppErrorType.Conflict);
        error.Failures.Should().ContainSingle().Which.Should().BeOfType<IndexedRangeWriteFailureModel>().Which.InputIndex.Should().Be(0);
        store.Writes.Should().Be(0);
        store.Rows.Single().Name.Should().Be("Market website");
    }

    [Fact]
    public async Task ApplyAsync_ShouldFailAtTheSourcesStage_WhenTheProposedParentDiffersFromTheStoredOne()
    {
        Stored("market_website", publisherId: Guid.CreateVersion7());
        var plan = Planned(await Sync().PlanAsync([SyncSamples.Source("market_website", "market")], Publishers()));

        var failed = await Sync().ApplyAsync(plan);

        failed.Should().BeOfType<Result<ContentSourceSyncOutcome>.Failure>().Subject.Error
            .Should().BeOfType<ContentPackageSyncError>().Which.ContentSourceKey.Should().Be(new ContentSourceKey("market_website"));
    }

    [Fact]
    public async Task ApplyAsync_ShouldWriteNothing_WhenOneOfTwoSourcesIsInvalid()
    {
        var plan = Planned(await Sync().PlanAsync([SyncSamples.Source("market_website", "market"), SyncSamples.Source("market_blog", "market",
            url: "https://blog.example/", name: "")], Publishers()));

        var failed = await Sync().ApplyAsync(plan);

        failed.Should().BeOfType<Result<ContentSourceSyncOutcome>.Failure>();
        store.Rows.Should().BeEmpty();
    }

    [Fact]
    public async Task ApplyAsync_ShouldMakeNoCall_WhenThePlanIsEmpty()
    {
        var outcome = Applied(await Sync().ApplyAsync(new ContentSourceSyncPlan()));

        outcome.Accepted.Should().BeEmpty();
        store.Writes.Should().Be(0);
    }

    private ContentSourceSyncService Sync() => new(store, new FakeTimeProvider(SyncSamples.Now));

    private Dictionary<OrganizationKey, Guid> Publishers() => new() { [Market] = acceptedPublisherId };

    private ContentSourceEntity Stored(string key, bool isRegistered = true, Guid? publisherId = null)
    {
        var row = new ContentSourceEntity
        {
            Id = Guid.CreateVersion7(), Key = new ContentSourceKey(key), ContentPublisherId = publisherId ?? acceptedPublisherId, ContentPublisherKey = Market,
            Name = "Market website", PlatformInstanceType = PlatformInstanceType.Other, Url = new Uri("https://market.example/"),
            ReadMethod = ContentSourceReadMethod.Page, IsRegistered = isRegistered, CreatedAt = SyncSamples.Now, UpdatedAt = SyncSamples.Now,
        };
        store.Rows.Add(row);
        return row;
    }

    private static ContentSourceSyncPlan Planned(Result<ContentSourceSyncPlan> result) =>
        result.Should().BeOfType<Result<ContentSourceSyncPlan>.Success>().Subject.Value;

    private static ContentSourceSyncOutcome Applied(Result<ContentSourceSyncOutcome> result) =>
        result.Should().BeOfType<Result<ContentSourceSyncOutcome>.Success>().Subject.Value;
}
