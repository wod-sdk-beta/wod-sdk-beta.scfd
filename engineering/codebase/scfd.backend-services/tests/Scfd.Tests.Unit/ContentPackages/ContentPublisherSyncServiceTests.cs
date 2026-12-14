using AwesomeAssertions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using WoD.Sdk.Beta.Be.Eca.ContentPublishers.Models;
using WoD.Sdk.Beta.Be.Files.Store;
using WoD.Sdk.Beta.Be.Files.Testing.Fakes;
using WoD.Sdk.Beta.Be.Files.Uploads;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Omd.Organizations.Models;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentPublishers.Entities;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentPublishers.Services;

namespace Scfd.Tests.Unit.ContentPackages;

/// <summary>The publisher sync's plan: add, update, retire, restore and the empty plan of an unchanged store.</summary>
public sealed class ContentPublisherSyncServiceTests : IAsyncDisposable
{
    private readonly MemoryContentPublisherRepository store = new();
    private readonly ServiceProvider files = new ServiceCollection().AddFakeFiles().BuildServiceProvider();

    [Fact]
    public async Task PlanAsync_ShouldAddADeclaredPublisher_WhenTheStoreHoldsNone()
    {
        var plan = await Sync(SyncSamples.Publisher("market")).PlanAsync(Logos("market"));

        plan.Added.Should().ContainSingle().Which.Should().Match<ContentPublisherEntity>(row => row.Key == new OrganizationKey("market") && row.IsRegistered);
        plan.Updated.Should().BeEmpty();
        store.Writes.Should().Be(0);
    }

    [Fact]
    public async Task PlanAsync_ShouldUpdateTheName_WhenTheDeclarationChangedIt()
    {
        var row = Stored("market");

        var plan = await Sync(SyncSamples.Publisher("market", name: "Renamed")).PlanAsync(Logos("market", row.LogoFileId));

        plan.Updated.Should().ContainSingle().Which.Should().Match<ContentPublisherEntity>(next => next.Id == row.Id && next.Name == "Renamed");
        plan.Added.Should().BeEmpty();
    }

    [Fact]
    public async Task PlanAsync_ShouldRetireAStoredPublisher_WhenNoPackageDeclaresIt()
    {
        var row = Stored("gone");

        var plan = await Sync().PlanAsync(new Dictionary<OrganizationKey, Guid>());

        plan.Retired.Should().ContainSingle().Which.Should().Match<ContentPublisherEntity>(next => next.Id == row.Id && !next.IsRegistered);
    }

    [Fact]
    public async Task PlanAsync_ShouldRestoreUnderTheSameId_WhenARetiredPublisherIsDeclaredAgain()
    {
        var row = Stored("market", isRegistered: false);

        var plan = await Sync(SyncSamples.Publisher("market")).PlanAsync(Logos("market", row.LogoFileId));

        plan.Restored.Should().ContainSingle().Which.Should().Match<ContentPublisherEntity>(next => next.Id == row.Id && next.IsRegistered);
        plan.Added.Should().BeEmpty();
    }

    [Fact]
    public async Task PlanAsync_ShouldBeEmpty_WhenNothingChanged()
    {
        var row = Stored("market");

        var plan = await Sync(SyncSamples.Publisher("market")).PlanAsync(Logos("market", row.LogoFileId));

        plan.IsEmpty.Should().BeTrue();
        (await Sync(SyncSamples.Publisher("market")).ApplyAsync(plan)).Should().BeOfType<Result.Success>();
        store.Writes.Should().Be(0);
    }

    [Fact]
    public async Task UploadLogosAsync_ShouldKeepTheStoredFile_WhenItHoldsTheSameBytes()
    {
        var first = await Sync(SyncSamples.Publisher("market")).UploadLogosAsync();
        var fileId = ((Result<IReadOnlyDictionary<OrganizationKey, Guid>>.Success)first).Value[new OrganizationKey("market")];
        Stored("market", logoFileId: fileId);

        var second = await Sync(SyncSamples.Publisher("market")).UploadLogosAsync();

        ((Result<IReadOnlyDictionary<OrganizationKey, Guid>>.Success)second).Value[new OrganizationKey("market")].Should().Be(fileId);
    }

    [Fact]
    public async Task UploadLogosAsync_ShouldUpload_WhenTheStoredFileIsMissing()
    {
        var row = Stored("market");

        var uploaded = await Sync(SyncSamples.Publisher("market")).UploadLogosAsync();

        ((Result<IReadOnlyDictionary<OrganizationKey, Guid>>.Success)uploaded).Value[new OrganizationKey("market")].Should().NotBe(row.LogoFileId);
    }

    public async ValueTask DisposeAsync() => await files.DisposeAsync();

    private ContentPublisherSyncService Sync(params ContentPublisherSpec[] declared)
    {
        var scope = files.CreateScope();
        return new(declared.Length == 0 ? [] : [SyncSamples.Package(declared, [])], store, scope.ServiceProvider.GetRequiredService<IFileStoreBroker>(),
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

    private static Dictionary<OrganizationKey, Guid> Logos(string key, Guid? fileId = null) => new() { [new OrganizationKey(key)] = fileId ?? Guid.CreateVersion7() };
}
