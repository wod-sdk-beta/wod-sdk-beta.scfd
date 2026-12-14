using AwesomeAssertions;
using Microsoft.Extensions.Time.Testing;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Enums;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Models;
using WoD.Sdk.Beta.Be.Omd.Organizations.Models;
using WoD.Sdk.Beta.Be.Platforms.Enums;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentPublishers.Entities;
using WoD.Sdk.Beta.Be.Scfd.Module.Sources.Entities;
using WoD.Sdk.Beta.Be.Scfd.Module.Sources.Services;

namespace Scfd.Tests.Unit.ContentPackages;

/// <summary>Source sync plan: add, update, retire, restore, conflict and the unchanged store's empty plan.</summary>
public sealed class ContentSourceSyncServiceTests
{
    private readonly MemoryContentPublisherRepository publishers = new();
    private readonly MemoryContentSourceRepository store = new();
    private readonly ContentPublisherEntity publisher;

    public ContentSourceSyncServiceTests()
    {
        publisher = new ContentPublisherEntity
        {
            Id = Guid.CreateVersion7(), Key = new OrganizationKey("market"), Name = "Market", Description = "The market.",
            LogoFileId = Guid.CreateVersion7(), IsRegistered = true, CreatedAt = SyncSamples.Now, UpdatedAt = SyncSamples.Now,
        };
        publishers.Rows.Add(publisher);
    }

    [Fact]
    public async Task PlanAsync_ShouldAddADeclaredSource_WhenTheStoreHoldsNone()
    {
        var plan = await Sync(SyncSamples.Source("market_website", "market")).PlanAsync();

        plan.Added.Should().ContainSingle().Which.Should().Match<ContentSourceEntity>(row => row.ContentPublisherId == publisher.Id && row.IsRegistered);
        store.Writes.Should().Be(0);
    }

    [Fact]
    public async Task PlanAsync_ShouldUpdateTheNameAndReadMethod_WhenTheDeclarationChangedThem()
    {
        var row = Stored("market_website");

        var plan = await Sync(SyncSamples.Source("market_website", "market", name: "Renamed") with { ReadMethod = ContentSourceReadMethod.Sitemap }).PlanAsync();

        plan.Updated.Should().ContainSingle().Which.Should().Match<ContentSourceEntity>(next =>
            next.Id == row.Id && next.Name == "Renamed" && next.ReadMethod == ContentSourceReadMethod.Sitemap);
    }

    [Fact]
    public async Task PlanAsync_ShouldRetireAStoredSource_WhenNoPackageDeclaresIt()
    {
        var row = Stored("gone_website");

        var plan = await Sync().PlanAsync();

        plan.Retired.Should().ContainSingle().Which.Should().Match<ContentSourceEntity>(next => next.Id == row.Id && !next.IsRegistered);
    }

    [Fact]
    public async Task PlanAsync_ShouldRestoreUnderTheSameId_WhenARetiredSourceIsDeclaredAgain()
    {
        var row = Stored("market_website", isRegistered: false);

        var plan = await Sync(SyncSamples.Source("market_website", "market")).PlanAsync();

        plan.Restored.Should().ContainSingle().Which.Should().Match<ContentSourceEntity>(next => next.Id == row.Id && next.IsRegistered);
    }

    [Fact]
    public async Task PlanAsync_ShouldReportAConflictAndWriteNothing_WhenTheUrlChanged()
    {
        Stored("market_website");

        var plan = await Sync(SyncSamples.Source("market_website", "market", url: "https://moved.example/", name: "Renamed")).PlanAsync();

        plan.Conflicts.Should().ContainSingle().Which.Key.Should().Be(new ContentSourceKey("market_website"));
        plan.IsEmpty.Should().BeTrue();
    }

    [Fact]
    public async Task PlanAsync_ShouldBeEmpty_WhenNothingChanged()
    {
        Stored("market_website");

        var plan = await Sync(SyncSamples.Source("market_website", "market")).PlanAsync();

        plan.IsEmpty.Should().BeTrue();
        plan.Conflicts.Should().BeEmpty();
    }

    private ContentSourceSyncService Sync(params ContentSourceSpec[] declared) =>
        new(declared.Length == 0 ? [] : [SyncSamples.Package([], declared)], store, publishers, new FakeTimeProvider(SyncSamples.Now));

    private ContentSourceEntity Stored(string key, bool isRegistered = true)
    {
        var row = new ContentSourceEntity
        {
            Id = Guid.CreateVersion7(), Key = new ContentSourceKey(key), ContentPublisherId = publisher.Id, ContentPublisherKey = publisher.Key,
            Name = "Market website", PlatformInstanceType = PlatformInstanceType.Other, Url = new Uri("https://market.example/"),
            ReadMethod = ContentSourceReadMethod.Page, IsRegistered = isRegistered, CreatedAt = SyncSamples.Now, UpdatedAt = SyncSamples.Now,
        };
        store.Rows.Add(row);
        return row;
    }
}
