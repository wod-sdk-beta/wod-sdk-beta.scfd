using AwesomeAssertions;
using Microsoft.Extensions.Time.Testing;
using WoD.Sdk.Beta.Be.Data.Abstractions;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Enums;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Models;
using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Foundation.Time;
using WoD.Sdk.Beta.Be.Omd.Organizations.Models;
using WoD.Sdk.Beta.Be.Platforms.Enums;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentPackages.Enums;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentPackages.Errors;
using WoD.Sdk.Beta.Be.Scfd.Module.Sources.Entities;
using WoD.Sdk.Beta.Be.Scfd.Module.Sources.Errors;
using WoD.Sdk.Beta.Be.Scfd.Module.Sources.Models;
using WoD.Sdk.Beta.Be.Scfd.Module.Sources.Services;

namespace Scfd.Tests.Unit.ContentPackages;

/// <summary>The source sync: parents from the publisher map, absence writes nothing, ids come from the store.</summary>
public sealed class ContentSourceSyncServiceTests
{
    private const string BlogUrl = "https://blog.example/";
    private static readonly OrganizationKey Market = new("market");
    private static readonly OrganizationKey Fair = new("fair");
    private readonly MemoryContentSourceRepository _store = new() { Clock = new FakeTimeProvider(SyncSamples.Now) };
    private readonly Guid _acceptedPublisherId = Guid.CreateVersion7();

    [Fact]
    public async Task SyncAsync_ShouldUpsertEveryDeclaredSourceInOneRange_UnderItsPublishersStoredId()
    {
        var fairId = Guid.CreateVersion7();
        var publishers = Publishers();
        publishers[Fair] = fairId;

        Applied(await Sync().SyncAsync(
            [
                SyncSamples.Source("market_website", "market"),
                SyncSamples.Source("fair_website", "fair", url: "https://fair.example/", name: "Fair website"),
                SyncSamples.Source("market_blog", "market", url: BlogUrl, name: "Market blog"),
            ],
            publishers));

        var sent = _store.UpsertCalls.Should().ContainSingle().Subject;
        sent.Should().BeEquivalentTo(
            [
                Expected("market_website", Market, _acceptedPublisherId, "https://market.example/", "Market website"),
                Expected("fair_website", Fair, fairId, "https://fair.example/", "Fair website"),
                Expected("market_blog", Market, _acceptedPublisherId, BlogUrl, "Market blog"),
            ],
            options => options.WithStrictOrdering().Excluding(row => row.Id));
        sent.Select(row => row.Id).Should().OnlyHaveUniqueItems().And.NotContain(Guid.Empty);
    }

    [Fact]
    public async Task SyncAsync_ShouldSendTheParentFromThePublisherMap_NotFromAStoredRow()
    {
        var stored = Stored("market_website", publisherId: Guid.CreateVersion7());

        await Sync().SyncAsync([SyncSamples.Source("market_website", "market")], Publishers());

        _store.UpsertCalls.Single().Single().ContentPublisherId.Should().Be(_acceptedPublisherId).And.NotBe(stored.ContentPublisherId);
    }

    [Fact]
    public async Task SyncAsync_ShouldFailAtTheSourcesStageBeforeAnyWrite_WhenAPublisherIsNotStored()
    {
        var failed = await Sync().SyncAsync(
            [SyncSamples.Source("market_website", "market"), SyncSamples.Source("fair_website", "fair", url: "https://fair.example/")],
            Publishers());

        var error = Failed(failed);
        error.StageType.Should().Be(ContentPackageSyncStageType.Sources);
        error.ContentSourceKey.Should().Be(new ContentSourceKey("fair_website"));
        error.ContentPublisherKey.Should().Be(Fair);
        error.Type.Should().Be(AppErrorType.Conflict);
        error.Cause.Should().NotBeNull();
        error.Failures.Should().BeEmpty();
        _store.UpsertCalls.Should().BeEmpty();
        _store.Rows.Should().BeEmpty();
    }

    [Fact]
    public async Task SyncAsync_ShouldInsertANewSource_ReportItsIdAsInserted_AndAcceptItUnderThatId()
    {
        var outcome = Applied(await Sync().SyncAsync([SyncSamples.Source("market_website", "market")], Publishers()));

        var stored = _store.Rows.Single();
        outcome.Added.Should().Be(1);
        outcome.InsertedIds.Should().Equal(stored.Id);
        outcome.Accepted[new ContentSourceKey("market_website")].Id.Should().Be(stored.Id);
    }

    [Fact]
    public async Task SyncAsync_ShouldAcceptAnUnchangedSourceUnderItsStoredId_WithoutCountingOrWritingIt()
    {
        var row = Stored("market_website");

        var outcome = Applied(await Sync().SyncAsync([SyncSamples.Source("market_website", "market")], Publishers()));

        _store.UpsertCalls.Single().Single().Id.Should().NotBe(row.Id, "a candidate id is only a proposal");
        outcome.Accepted[row.Key].Id.Should().Be(row.Id);
        outcome.InsertedIds.Should().BeEmpty();
        (outcome.Added + outcome.Updated).Should().Be(0);
        _store.Writes.Should().Be(0);
    }

    [Fact]
    public async Task SyncAsync_ShouldCountAnUpdate_WhenTheNameOrReadMethodChanged()
    {
        var row = Stored("market_website");

        var outcome = Applied(await Sync().SyncAsync([SyncSamples.Source("market_website", "market", name: "Renamed") with
        {
            ReadMethod = ContentSourceReadMethod.Sitemap,
        }], Publishers()));

        outcome.Updated.Should().Be(1);
        outcome.Added.Should().Be(0);
        outcome.InsertedIds.Should().BeEmpty();
        outcome.Accepted[row.Key].Id.Should().Be(row.Id);
        _store.Rows.Single().Should().Match<ContentSourceEntity>(next =>
            next.Id == row.Id && next.Name == "Renamed" && next.ReadMethod == ContentSourceReadMethod.Sitemap);
    }

    [Fact]
    public async Task SyncAsync_ShouldCountEachChangeOnce_AndListOnlyNewIdsAsInserted_WhenOneRangeMixesThem()
    {
        var unchanged = Stored("market_website");
        var changed = Stored("market_blog", url: BlogUrl);

        var outcome = Applied(await Sync().SyncAsync(
            [
                SyncSamples.Source("market_website", "market"),
                SyncSamples.Source("market_blog", "market", url: BlogUrl, name: "Renamed"),
                SyncSamples.Source("market_shop", "market", url: "https://shop.example/"),
            ],
            Publishers()));

        var inserted = _store.Rows.Single(row => row.Key.Value == "market_shop");
        outcome.Added.Should().Be(1);
        outcome.Updated.Should().Be(1);
        outcome.InsertedIds.Should().Equal(inserted.Id);
        outcome.Accepted.ToDictionary(pair => pair.Key, pair => pair.Value.Id).Should().BeEquivalentTo(
            new Dictionary<ContentSourceKey, Guid>
            {
                [unchanged.Key] = unchanged.Id,
                [changed.Key] = changed.Id,
                [inserted.Key] = inserted.Id,
            });
    }

    [Fact]
    public async Task SyncAsync_ShouldLeaveAnAbsentSourceUntouched_AndCountItNowhere()
    {
        var gone = Stored("gone_website", url: "https://gone.example/");
        var before = gone with { };

        var outcome = Applied(await Sync().SyncAsync([SyncSamples.Source("market_website", "market")], Publishers()));

        outcome.Added.Should().Be(1);
        outcome.Updated.Should().Be(0);
        outcome.Accepted.Keys.Should().BeEquivalentTo([new ContentSourceKey("market_website")]);
        _store.UpsertCalls.Single().Select(row => row.Key.Value).Should().Equal("market_website");
        _store.Rows.Single(row => row.Key == gone.Key).Should().Be(before);
    }

    [Fact]
    public async Task SyncAsync_ShouldCountAReturningSourceAsUnchanged_AfterASyncThatLeftItOut()
    {
        ContentSourceSpec website = SyncSamples.Source("market_website", "market");
        var first = Applied(await Sync().SyncAsync([website], Publishers()));
        Applied(await Sync().SyncAsync([SyncSamples.Source("market_blog", "market", url: BlogUrl)], Publishers()));

        var returned = Applied(await Sync().SyncAsync([website], Publishers()));

        returned.Accepted[website.Key].Id.Should().Be(first.Accepted[website.Key].Id);
        returned.InsertedIds.Should().BeEmpty();
        (returned.Added + returned.Updated).Should().Be(0);
        _store.Writes.Should().Be(2, "only the two inserts wrote");
    }

    [Fact]
    public async Task SyncAsync_ShouldFailAtTheSourcesStageWithTheSourceKey_WhenTheUrlChanged_AndWriteNothing()
    {
        Stored("market_website");

        var failed = await Sync().SyncAsync(
            [SyncSamples.Source("market_website", "market", url: "https://moved.example/", name: "Renamed")], Publishers());

        var error = Failed(failed);
        error.StageType.Should().Be(ContentPackageSyncStageType.Sources);
        error.ContentSourceKey.Should().Be(new ContentSourceKey("market_website"));
        error.ContentPublisherKey.Should().Be(Market);
        error.Type.Should().Be(AppErrorType.Conflict);
        error.Failures.Should().ContainSingle().Which.Should().BeOfType<IndexedRangeWriteFailureModel>().Which.InputIndex.Should().Be(0);
        _store.Writes.Should().Be(0);
        _store.Rows.Single().Name.Should().Be("Market website");
    }

    [Fact]
    public async Task SyncAsync_ShouldFailAtTheSourcesStage_WhenTheProposedParentDiffersFromTheStoredOne()
    {
        Stored("market_website", publisherId: Guid.CreateVersion7());

        var failed = await Sync().SyncAsync([SyncSamples.Source("market_website", "market")], Publishers());

        Failed(failed).ContentSourceKey.Should().Be(new ContentSourceKey("market_website"));
        _store.Writes.Should().Be(0);
    }

    [Fact]
    public async Task SyncAsync_ShouldWriteNothing_WhenOneOfTwoSourcesIsInvalid()
    {
        var failed = await Sync().SyncAsync(
            [SyncSamples.Source("market_website", "market"), SyncSamples.Source("market_blog", "market", url: BlogUrl, name: "")],
            Publishers());

        var error = Failed(failed);
        error.ContentSourceKey.Should().Be(new ContentSourceKey("market_blog"));
        error.Type.Should().Be(AppErrorType.Validation);
        error.Failures.Should().ContainSingle().Which.Should().BeOfType<IndexedRangeWriteFailureModel>().Which.InputIndex.Should().Be(1);
        _store.Rows.Should().BeEmpty();
    }

    [Fact]
    public async Task SyncAsync_ShouldReturnTheStoresFailureWithoutAKey_WhenItNamesNoInput()
    {
        _store.UpsertError = ContentSourceSyncErrors.RangeAddressTaken();

        var failed = await Sync().SyncAsync([SyncSamples.Source("market_website", "market")], Publishers());

        var error = Failed(failed);
        error.StageType.Should().Be(ContentPackageSyncStageType.Sources);
        error.ContentSourceKey.Should().BeNull();
        error.ContentPublisherKey.Should().BeNull();
        error.Type.Should().Be(AppErrorType.Conflict);
        error.Failures.Should().ContainSingle().Which.Error.Should().BeSameAs(_store.UpsertError);
    }

    [Fact]
    public async Task SyncAsync_ShouldMakeNoCall_WhenNothingIsDeclared()
    {
        var gone = Stored("gone_website");

        var outcome = Applied(await Sync().SyncAsync([], Publishers()));

        outcome.Accepted.Should().BeEmpty();
        outcome.InsertedIds.Should().BeEmpty();
        (outcome.Added + outcome.Updated).Should().Be(0);
        _store.UpsertCalls.Should().BeEmpty();
        _store.Rows.Should().ContainSingle().Which.Should().BeSameAs(gone);
    }

    private ContentSourceSyncService Sync()
    {
        return new(_store, new UtcClock(new FakeTimeProvider(SyncSamples.Now)));
    }

    private Dictionary<OrganizationKey, Guid> Publishers()
    {
        return new() { [Market] = _acceptedPublisherId };
    }

    private ContentSourceEntity Stored(
        string key,
        string url = "https://market.example/",
        Guid? publisherId = null)
    {
        var row = new ContentSourceEntity
        {
            Id = Guid.CreateVersion7(), Key = new ContentSourceKey(key), ContentPublisherId = publisherId ?? _acceptedPublisherId, ContentPublisherKey = Market,
            Name = "Market website", PlatformInstanceType = PlatformInstanceType.Other, Url = new Uri(url),
            ReadMethod = ContentSourceReadMethod.Page, CreatedAt = SyncSamples.Now, UpdatedAt = SyncSamples.Now,
        };
        _store.Rows.Add(row);
        return row;
    }

    /// <summary>Builds the row the sync proposes for a sample source; its id is a fresh proposal, so none is set.</summary>
    private static ContentSourceEntity Expected(
        string key,
        OrganizationKey publisherKey,
        Guid publisherId,
        string url,
        string name)
    {
        return new()
        {
            Id = Guid.Empty, Key = new ContentSourceKey(key), ContentPublisherId = publisherId, ContentPublisherKey = publisherKey,
            Name = name, PlatformInstanceType = PlatformInstanceType.Other, Url = new Uri(url),
            ReadMethod = ContentSourceReadMethod.Page,
        };
    }

    private static ContentSourceSyncOutcome Applied(Result<ContentSourceSyncOutcome> result)
    {
        return result.Should().BeOfType<Result<ContentSourceSyncOutcome>.Success>().Subject.Value;
    }

    private static ContentPackageSyncError Failed(Result<ContentSourceSyncOutcome> result)
    {
        return result.Should().BeOfType<Result<ContentSourceSyncOutcome>.Failure>().Subject.Error
            .Should().BeOfType<ContentPackageSyncError>().Subject;
    }
}
