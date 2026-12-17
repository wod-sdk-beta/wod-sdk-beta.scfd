using AwesomeAssertions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using WoD.Sdk.Beta.Be.Data.Abstractions;
using WoD.Sdk.Beta.Be.Eca.ContentPublishers.Models;
using WoD.Sdk.Beta.Be.Files.Store;
using WoD.Sdk.Beta.Be.Files.Testing.Fakes;
using WoD.Sdk.Beta.Be.Files.Uploads;
using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Omd.Organizations.Models;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentPackages.Enums;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentPackages.Errors;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentPublishers.Entities;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentPublishers.Models;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentPublishers.Services;

namespace Scfd.Tests.Unit.ContentPackages;

/// <summary>The publisher sync: every declaration goes in, absence writes nothing, a restoration counts once.</summary>
public sealed class ContentPublisherSyncServiceTests : IAsyncDisposable
{
    private readonly MemoryContentPublisherRepository store = new() { Clock = new FakeTimeProvider(SyncSamples.Now) };
    private readonly ServiceProvider files = new ServiceCollection().AddFakeFiles().BuildServiceProvider();

    [Fact]
    public async Task PlanAsync_ShouldProposeEveryDeclaredPublisherInOrder_AndWriteNothing()
    {
        var gone = Stored("gone");

        var plan = await Sync().PlanAsync([SyncSamples.Publisher("market"), SyncSamples.Publisher("fair")], Logos("market", "fair"));

        plan.Inputs.Select(row => row.Key.Value).Should().Equal("market", "fair");
        plan.Inputs.Should().OnlyContain(row => row.IsRegistered && row.Id != Guid.Empty && row.Id != gone.Id);
        plan.UnregisteredKeys.Should().BeEmpty();
        store.Writes.Should().Be(0);
    }

    [Fact]
    public async Task PlanAsync_ShouldNameTheDeclaredKeysStoredUnregistered_AndNoOther()
    {
        Stored("market", isRegistered: false);
        Stored("fair");
        Stored("legacy", isRegistered: false);

        var plan = await Sync().PlanAsync([SyncSamples.Publisher("market"), SyncSamples.Publisher("fair")], Logos("market", "fair"));

        plan.UnregisteredKeys.Should().BeEquivalentTo([new OrganizationKey("market")]);
    }

    [Fact]
    public async Task PlanAsync_ShouldPlanNothing_WhenNothingIsDeclared()
    {
        Stored("gone");

        var plan = await Sync().PlanAsync([], new Dictionary<OrganizationKey, Guid>());

        plan.Inputs.Should().BeEmpty();
        plan.UnregisteredKeys.Should().BeEmpty();
    }

    [Fact]
    public async Task ApplyAsync_ShouldInsertANewPublisher_AndReturnItsId()
    {
        var plan = await Sync().PlanAsync([SyncSamples.Publisher("market")], Logos("market"));

        var outcome = Applied(await Sync().ApplyAsync(plan));

        outcome.Added.Should().Be(1);
        outcome.Updated.Should().Be(0);
        outcome.Restored.Should().Be(0);
        outcome.StoredIds[new OrganizationKey("market")].Should().Be(store.Rows.Single().Id);
    }

    [Fact]
    public async Task ApplyAsync_ShouldCountAnOrdinaryUpdate_WhenARegisteredPublisherChanged()
    {
        var row = Stored("market");
        var plan = await Sync().PlanAsync([SyncSamples.Publisher("market", name: "Renamed")], Logos("market", row.LogoFileId));

        var outcome = Applied(await Sync().ApplyAsync(plan));

        outcome.Updated.Should().Be(1);
        outcome.Added.Should().Be(0);
        outcome.Restored.Should().Be(0);
        store.Rows.Single().Should().Match<ContentPublisherEntity>(next => next.Id == row.Id && next.Name == "Renamed");
    }

    [Fact]
    public async Task ApplyAsync_ShouldCountOneRestoration_AndNoOrdinaryUpdate_WhenAnUnregisteredPublisherReturns()
    {
        var row = Stored("market", isRegistered: false);
        var plan = await Sync().PlanAsync([SyncSamples.Publisher("market", name: "Renamed")], Logos("market", row.LogoFileId));

        var outcome = Applied(await Sync().ApplyAsync(plan));

        outcome.Restored.Should().Be(1);
        outcome.Updated.Should().Be(0);
        outcome.StoredIds[row.Key].Should().Be(row.Id);
        store.Rows.Single().IsRegistered.Should().BeTrue();
    }

    [Fact]
    public async Task ApplyAsync_ShouldCountNothingAndWriteNothing_WhenNothingChanged_AndKeepTheStoredId()
    {
        var row = Stored("market");
        var plan = await Sync().PlanAsync([SyncSamples.Publisher("market")], Logos("market", row.LogoFileId));
        plan.Inputs.Single().Id.Should().NotBe(row.Id, "a candidate id is only a proposal");

        var outcome = Applied(await Sync().ApplyAsync(plan));

        outcome.Added.Should().Be(0);
        outcome.Updated.Should().Be(0);
        outcome.Restored.Should().Be(0);
        outcome.StoredIds[row.Key].Should().Be(row.Id);
        store.Writes.Should().Be(0);
    }

    [Fact]
    public async Task ApplyAsync_ShouldLeaveAnAbsentPublisherUntouched_AndCountItNowhere()
    {
        var gone = Stored("gone");
        var plan = await Sync().PlanAsync([SyncSamples.Publisher("market")], Logos("market"));

        var outcome = Applied(await Sync().ApplyAsync(plan));

        outcome.Added.Should().Be(1);
        outcome.Updated.Should().Be(0);
        outcome.Restored.Should().Be(0);
        store.Rows.Single(row => row.Key == gone.Key).Should().Be(gone);
        store.Rows.Should().HaveCount(2);
    }

    [Fact]
    public async Task ApplyAsync_ShouldFailAtThePublishersStageWithTheFailedKey_WhenTheRangeIsRejected()
    {
        var plan = await Sync().PlanAsync([SyncSamples.Publisher("market"), SyncSamples.Publisher("fair", name: "")], Logos("market", "fair"));

        var failed = await Sync().ApplyAsync(plan);

        var error = failed.Should().BeOfType<Result<ContentPublisherSyncOutcome>.Failure>().Subject.Error
            .Should().BeOfType<ContentPackageSyncError>().Subject;
        error.StageType.Should().Be(ContentPackageSyncStageType.Publishers);
        error.ContentPublisherKey.Should().Be(new OrganizationKey("fair"));
        error.ContentSourceKey.Should().BeNull();
        error.Type.Should().Be(AppErrorType.Validation);
        error.Failures.Should().ContainSingle().Which.Should().BeOfType<IndexedRangeWriteFailureModel>().Which.InputIndex.Should().Be(1);
        error.Cause.Should().BeNull();
        error.Metadata.Should().BeNull();
        store.Rows.Should().BeEmpty();
    }

    [Fact]
    public async Task ApplyAsync_ShouldMakeNoCall_WhenThePlanIsEmpty()
    {
        var outcome = Applied(await Sync().ApplyAsync(new ContentPublisherSyncPlan()));

        outcome.StoredIds.Should().BeEmpty();
        store.Writes.Should().Be(0);
    }

    [Fact]
    public async Task UploadLogosAsync_ShouldKeepTheStoredFile_WhenItHoldsTheSameBytes()
    {
        var first = await Sync().UploadLogosAsync([SyncSamples.Publisher("market")]);
        var fileId = ((Result<IReadOnlyDictionary<OrganizationKey, Guid>>.Success)first).Value[new OrganizationKey("market")];
        Stored("market", logoFileId: fileId);

        var second = await Sync().UploadLogosAsync([SyncSamples.Publisher("market")]);

        ((Result<IReadOnlyDictionary<OrganizationKey, Guid>>.Success)second).Value[new OrganizationKey("market")].Should().Be(fileId);
    }

    [Fact]
    public async Task UploadLogosAsync_ShouldUpload_WhenTheStoredFileIsMissing()
    {
        var row = Stored("market");

        var uploaded = await Sync().UploadLogosAsync([SyncSamples.Publisher("market")]);

        ((Result<IReadOnlyDictionary<OrganizationKey, Guid>>.Success)uploaded).Value[new OrganizationKey("market")].Should().NotBe(row.LogoFileId);
    }

    public async ValueTask DisposeAsync() => await files.DisposeAsync();

    private ContentPublisherSyncService Sync()
    {
        var scope = files.CreateScope();
        return new(store, scope.ServiceProvider.GetRequiredService<IFileStoreBroker>(),
            scope.ServiceProvider.GetRequiredService<IFileUploadsBroker>(), new FakeTimeProvider(SyncSamples.Now));
    }

    private ContentPublisherEntity Stored(string key, bool isRegistered = true, Guid? logoFileId = null)
    {
        var row = new ContentPublisherEntity
        {
            Id = Guid.CreateVersion7(), Key = new OrganizationKey(key), Name = "Market", Description = $"The {key} market.",
            LogoFileId = logoFileId ?? Guid.CreateVersion7(), IsRegistered = isRegistered, CreatedAt = SyncSamples.Now, UpdatedAt = SyncSamples.Now,
        };
        store.Rows.Add(row);
        return row;
    }

    private static Dictionary<OrganizationKey, Guid> Logos(params string[] keys) =>
        keys.ToDictionary(key => new OrganizationKey(key), _ => Guid.CreateVersion7());

    private static Dictionary<OrganizationKey, Guid> Logos(string key, Guid fileId) => new() { [new OrganizationKey(key)] = fileId };

    private static ContentPublisherSyncOutcome Applied(Result<ContentPublisherSyncOutcome> result) =>
        result.Should().BeOfType<Result<ContentPublisherSyncOutcome>.Success>().Subject.Value;
}
