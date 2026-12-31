using System.Text;
using AwesomeAssertions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;
using WoD.Sdk.Beta.Be.Data.Abstractions;
using WoD.Sdk.Beta.Be.Eca.ContentPackages.Models;
using WoD.Sdk.Beta.Be.Eca.ContentPublishers.Constants;
using WoD.Sdk.Beta.Be.Eca.ContentPublishers.Models;
using WoD.Sdk.Beta.Be.Files.Content;
using WoD.Sdk.Beta.Be.Files.Store;
using WoD.Sdk.Beta.Be.Files.Testing.Fakes;
using WoD.Sdk.Beta.Be.Files.Uploads;
using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Foundation.Localization;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Foundation.Time;
using WoD.Sdk.Beta.Be.Foundation.Validation;
using WoD.Sdk.Beta.Be.Omd.Organizations.Models;
using WoD.Sdk.Beta.Be.Scfd.Module;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentPackages.Enums;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentPackages.Errors;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentPublishers.Entities;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentPublishers.Errors;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentPublishers.Models;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentPublishers.Services;

namespace Scfd.Tests.Unit.ContentPackages;

/// <summary>The publisher sync: every declaration goes in, absence writes nothing, ids come from the store.</summary>
public sealed class ContentPublisherSyncServiceTests : IAsyncDisposable
{
    private readonly MemoryContentPublisherRepository _store = new() { Clock = new FakeTimeProvider(SyncSamples.Now) };
    private readonly MemoryContentPublisherTextRepository _texts = new();
    private readonly ServiceProvider _files = new ServiceCollection().AddFakeFiles().BuildServiceProvider();

    [Fact]
    public async Task SyncAsync_ShouldUpsertEveryDeclaredPublisherInOneRange_InDeclarationOrder()
    {
        var logos = Logos("market", "fair");

        Applied(await Sync().SyncAsync([SyncSamples.Publisher("market"), SyncSamples.Publisher("fair", name: "Fair")], logos));

        var sent = _store.UpsertCalls.Should().ContainSingle().Subject;
        sent.Should().BeEquivalentTo([Expected("market", "Market", logos), Expected("fair", "Fair", logos)],
            options => options.WithStrictOrdering().Excluding(row => row.Id));
        sent.Select(row => row.Id).Should().OnlyHaveUniqueItems().And.NotContain(Guid.Empty);
    }

    [Fact]
    public async Task SyncAsync_ShouldMakeNoCall_WhenNothingIsDeclared()
    {
        var gone = Stored("gone");

        var outcome = Applied(await Sync().SyncAsync([], new Dictionary<OrganizationKey, Guid>()));

        outcome.StoredIds.Should().BeEmpty();
        (outcome.Added + outcome.Updated).Should().Be(0);
        _store.UpsertCalls.Should().BeEmpty();
        _store.Rows.Should().ContainSingle().Which.Should().BeSameAs(gone);
    }

    [Fact]
    public async Task SyncAsync_ShouldInsertANewPublisher_AndReturnItsId()
    {
        var outcome = Applied(await Sync().SyncAsync([SyncSamples.Publisher("market")], Logos("market")));

        outcome.Added.Should().Be(1);
        outcome.Updated.Should().Be(0);
        outcome.StoredIds[new OrganizationKey("market")].Should().Be(_store.Rows.Single().Id);
    }

    [Fact]
    public async Task SyncAsync_ShouldCountAnUpdate_WhenAStoredPublisherChanged()
    {
        var row = Stored("market");

        var outcome = Applied(await Sync().SyncAsync([SyncSamples.Publisher("market", name: "Renamed")], Logos("market", row.LogoFileId)));

        outcome.Updated.Should().Be(1);
        outcome.Added.Should().Be(0);
        outcome.StoredIds[row.Key].Should().Be(row.Id);
        _store.Rows.Single().Should().Match<ContentPublisherEntity>(next => next.Id == row.Id && next.Name == "Renamed");
    }

    [Fact]
    public async Task SyncAsync_ShouldReturnTheStoredIdAndWriteNothing_WhenNothingChanged()
    {
        var row = Stored("market");

        var outcome = Applied(await Sync().SyncAsync([SyncSamples.Publisher("market")], Logos("market", row.LogoFileId)));

        _store.UpsertCalls.Single().Single().Id.Should().NotBe(row.Id, "a candidate id is only a proposal");
        outcome.Added.Should().Be(0);
        outcome.Updated.Should().Be(0);
        outcome.StoredIds[row.Key].Should().Be(row.Id);
        _store.Writes.Should().Be(0);
    }

    [Fact]
    public async Task SyncAsync_ShouldCountEachChangeOnce_AndReturnEveryStoredId_WhenOneRangeMixesThem()
    {
        var unchanged = Stored("market");
        var changed = Stored("fair");
        var logos = Logos("market", "fair", "stall");
        logos[unchanged.Key] = unchanged.LogoFileId;
        logos[changed.Key] = changed.LogoFileId;

        var outcome = Applied(await Sync().SyncAsync(
            [SyncSamples.Publisher("market"), SyncSamples.Publisher("fair", name: "Renamed"), SyncSamples.Publisher("stall")], logos));

        outcome.Added.Should().Be(1);
        outcome.Updated.Should().Be(1);
        outcome.StoredIds.Should().BeEquivalentTo(new Dictionary<OrganizationKey, Guid>
        {
            [unchanged.Key] = unchanged.Id,
            [changed.Key] = changed.Id,
            [new OrganizationKey("stall")] = _store.Rows.Single(row => row.Key.Value == "stall").Id,
        });
    }

    [Fact]
    public async Task SyncAsync_ShouldLeaveAnAbsentPublisherUntouched_AndCountItNowhere()
    {
        var gone = Stored("gone");
        var before = gone with { };

        var outcome = Applied(await Sync().SyncAsync([SyncSamples.Publisher("market")], Logos("market")));

        outcome.Added.Should().Be(1);
        outcome.Updated.Should().Be(0);
        outcome.StoredIds.Keys.Should().Equal(new OrganizationKey("market"));
        _store.UpsertCalls.Single().Select(row => row.Key.Value).Should().Equal("market");
        _store.Rows.Single(row => row.Key == gone.Key).Should().Be(before);
        _store.Rows.Should().HaveCount(2);
    }

    [Fact]
    public async Task SyncAsync_ShouldCountAReturningPublisherAsUnchanged_AfterASyncThatLeftItOut()
    {
        var logos = Logos("market", "fair");
        var first = Applied(await Sync().SyncAsync([SyncSamples.Publisher("market")], logos));
        Applied(await Sync().SyncAsync([SyncSamples.Publisher("fair")], logos));

        var returned = Applied(await Sync().SyncAsync([SyncSamples.Publisher("market")], logos));

        var key = new OrganizationKey("market");
        returned.StoredIds[key].Should().Be(first.StoredIds[key]);
        (returned.Added + returned.Updated).Should().Be(0);
        _store.Writes.Should().Be(2, "only the two inserts wrote");
    }

    [Fact]
    public async Task SyncAsync_ShouldFailAtThePublishersStageWithTheFailedKey_WhenTheRangeIsRejected()
    {
        var failed = await Sync().SyncAsync(
            [SyncSamples.Publisher("market"), SyncSamples.Publisher("fair", name: "")], Logos("market", "fair"));

        var error = Failed(failed);
        error.StageType.Should().Be(ContentPackageSyncStageType.Publishers);
        error.ContentPublisherKey.Should().Be(new OrganizationKey("fair"));
        error.ContentSourceKey.Should().BeNull();
        error.Type.Should().Be(AppErrorType.Validation);
        error.Failures.Should().ContainSingle().Which.Should().BeOfType<IndexedRangeWriteFailureModel>().Which.InputIndex.Should().Be(1);
        error.Cause.Should().BeNull();
        error.Metadata.Should().BeNull();
        _store.Rows.Should().BeEmpty();
    }

    [Fact]
    public async Task SyncAsync_ShouldReturnTheStoresFailureWithoutAKey_WhenItNamesNoInput()
    {
        _store.UpsertError = ContentPublisherErrors.RangeNameTaken();

        var failed = await Sync().SyncAsync([SyncSamples.Publisher("market")], Logos("market"));

        var error = Failed(failed);
        error.StageType.Should().Be(ContentPackageSyncStageType.Publishers);
        error.ContentPublisherKey.Should().BeNull();
        error.Type.Should().Be(AppErrorType.Conflict);
        error.Failures.Should().ContainSingle().Which.Error.Should().BeSameAs(_store.UpsertError);
    }

    [Theory]
    [InlineData("<script>alert(1)</script>")]
    [InlineData("<a href=\"javascript:alert(1)\"><path d=\"M0 0\"/></a>")]
    public async Task UploadLogosAsync_ShouldRefuseASvgLogoOutsideTheAllowList_BeforeAnyUpload(string inner)
    {
        var logo = new FileContentSpec
        {
            ContentType = "image/svg+xml", Content = Encoding.UTF8.GetBytes($"<svg xmlns=\"http://www.w3.org/2000/svg\">{inner}</svg>"),
        };
        var uploads = new CountingUploads();

        var refused = await Sync(uploads).UploadLogosAsync([SyncSamples.Publisher("fair"), SyncSamples.Publisher("market") with { Logo = logo }]);

        var error = refused.Should().BeOfType<Result<IReadOnlyDictionary<OrganizationKey, Guid>>.Failure>().Subject.Error
            .Should().BeOfType<ContentPackageSyncError>().Subject;
        error.StageType.Should().Be(ContentPackageSyncStageType.Logos);
        error.ContentPublisherKey.Should().Be(new OrganizationKey("market"));
        error.Type.Should().Be(AppErrorType.Validation);
        uploads.Specs.Should().BeEmpty("no publisher's logo goes to Files once one is refused");
    }

    [Theory]
    [InlineData("text/html")]
    [InlineData("image/png")]
    [InlineData("image/SVG+XML")]
    public async Task UploadLogosAsync_ShouldRefuseALogoOfAnotherType_BeforeAnyUpload(string contentType)
    {
        var logo = new FileContentSpec
        {
            ContentType = contentType, Content = "<svg xmlns=\"http://www.w3.org/2000/svg\"><script>alert(1)</script></svg>"u8.ToArray(),
        };
        var uploads = new CountingUploads();

        var refused = await Sync(uploads).UploadLogosAsync([SyncSamples.Publisher("market") with { Logo = logo }]);

        refused.Should().BeOfType<Result<IReadOnlyDictionary<OrganizationKey, Guid>>.Failure>().Which.Error.Type.Should().Be(AppErrorType.Validation);
        uploads.Specs.Should().BeEmpty("Files would serve the bytes as the declared type, unread by the allow-list");
    }

    [Fact]
    public async Task SyncTextsAsync_ShouldStoreWhatTheBrandDeclares_AndForgetWhatItNoLongerDoes()
    {
        var market = new OrganizationKey("market");
        var (id, other) = (Guid.CreateVersion7(), Guid.CreateVersion7());
        _texts.Rows.AddRange([new(id, "kk", "Базар."), new(other, "ru", "Другой.")]);

        var synced = await Sync().SyncTextsAsync([Declared(("ru", "Рынок."), ("uz", "Bozor."))], new Dictionary<OrganizationKey, Guid> { [market] = id });

        synced.Should().BeOfType<Result.Success>();
        _texts.Rows.Should().BeEquivalentTo<ContentPublisherTextModel>([new(other, "ru", "Другой."), new(id, "ru", "Рынок."), new(id, "uz", "Bozor.")],
            "a publisher this host does not declare keeps its texts");
    }

    [Fact]
    public async Task SyncTextsAsync_ShouldStoreNoTranslation_WhenThePublisherShowsAnotherTextThanTheBrand()
    {
        var market = new OrganizationKey("market");
        var package = Declared(("ru", "Рынок."));
        package = package with { ContentPublishers = [package.ContentPublishers[0] with { Description = "Another text." }] };

        (await Sync().SyncTextsAsync([package], new Dictionary<OrganizationKey, Guid> { [market] = Guid.CreateVersion7() }))
            .Should().BeOfType<Result.Success>();

        _texts.Rows.Should().BeEmpty();
    }

    [Fact]
    public async Task SyncTextsAsync_ShouldNameThePublisherAndTheLanguage_WhenATranslationIsTooLong()
    {
        var tooLong = new string('я', ContentPublisherConstants.MaxDescriptionLength + 1);

        var synced = await Sync().SyncTextsAsync([Declared(("ru", tooLong))],
            new Dictionary<OrganizationKey, Guid> { [new OrganizationKey("market")] = Guid.CreateVersion7() });

        var error = synced.Should().BeOfType<Result.Failure>().Subject.Error.Should().BeOfType<ContentPackageSyncError>().Subject;
        (error.StageType, error.ContentPublisherKey?.Value).Should().Be((ContentPackageSyncStageType.Publishers, "market"));
        ((ValidationError)error.Cause!).Failures.Should().ContainSingle().Which.Message.Should().Contain("'ru'").And.NotContain(tooLong);
        _texts.Rows.Should().BeEmpty();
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

    [Fact]
    public async Task UploadLogosAsync_ShouldNameTheFileByThePublisher()
    {
        var uploads = new CountingUploads();

        await Sync(uploads).UploadLogosAsync([SyncSamples.Publisher("market")]);

        uploads.Specs.Should().ContainSingle().Which.Name.Should().Be("market.svg");
    }

    [Fact]
    public async Task UploadLogosAsync_ShouldAcceptAndKeepTheFile_WhenFilesSpellsItsHashInTheOtherLetterCase()
    {
        var upperCase = new UpperCaseHashFiles(_files.CreateScope().ServiceProvider);
        var first = await Sync(upperCase, upperCase).UploadLogosAsync([SyncSamples.Publisher("market")]);
        var fileId = first.Should().BeOfType<Result<IReadOnlyDictionary<OrganizationKey, Guid>>.Success>()
            .Subject.Value[new OrganizationKey("market")];
        Stored("market", logoFileId: fileId);
        var uploads = new CountingUploads();

        var second = await Sync(uploads, upperCase).UploadLogosAsync([SyncSamples.Publisher("market")]);

        second.Should().BeOfType<Result<IReadOnlyDictionary<OrganizationKey, Guid>>.Success>()
            .Which.Value[new OrganizationKey("market")].Should().Be(fileId);
        uploads.Specs.Should().BeEmpty("the stored file holds the declared bytes");
    }

    public async ValueTask DisposeAsync() => await _files.DisposeAsync();

    private ContentPublisherSyncService Sync(IFileUploadsBroker? uploads = null, IFileStoreBroker? reads = null)
    {
        var scope = _files.CreateScope();
        return new(_store, _texts, reads ?? scope.ServiceProvider.GetRequiredService<IFileStoreBroker>(),
            uploads ?? scope.ServiceProvider.GetRequiredService<IFileUploadsBroker>(), Options.Create(new ScfdModuleOptions()),
            new UtcClock(new FakeTimeProvider(SyncSamples.Now)));
    }

    /// <summary>Builds a package whose brand says in other languages what the sample publisher shows.</summary>
    private static ContentPackageDeclaration Declared(params (string Language, string Text)[] translations)
    {
        var publisher = SyncSamples.Publisher("market");
        var description = new LocalizedText(publisher.Description, translations.ToDictionary(text => text.Language, text => text.Text));

        return SyncSamples.Package([publisher], []) with { Brands = [SyncSamples.Brand("market", description)] };
    }

    private ContentPublisherEntity Stored(string key, Guid? logoFileId = null)
    {
        var row = new ContentPublisherEntity
        {
            Id = Guid.CreateVersion7(), Key = new OrganizationKey(key), Name = "Market", Description = $"The {key} market.",
            LogoFileId = logoFileId ?? Guid.CreateVersion7(), CreatedAt = SyncSamples.Now, UpdatedAt = SyncSamples.Now,
        };
        _store.Rows.Add(row);
        return row;
    }

    /// <summary>Builds the row the sync proposes for a sample publisher; its id is a fresh proposal, so none is set.</summary>
    private static ContentPublisherEntity Expected(
        string key,
        string name,
        IReadOnlyDictionary<OrganizationKey, Guid> logos) => new()
    {
        Id = Guid.Empty, Key = new OrganizationKey(key), Name = name, Description = $"The {key} market.",
        LogoFileId = logos[new OrganizationKey(key)],
    };

    private static Dictionary<OrganizationKey, Guid> Logos(params string[] keys) =>
        keys.ToDictionary(key => new OrganizationKey(key), _ => Guid.CreateVersion7());

    private static Dictionary<OrganizationKey, Guid> Logos(string key, Guid fileId) => new() { [new OrganizationKey(key)] = fileId };

    private static ContentPublisherSyncOutcome Applied(Result<ContentPublisherSyncOutcome> result) =>
        result.Should().BeOfType<Result<ContentPublisherSyncOutcome>.Success>().Subject.Value;

    private static ContentPackageSyncError Failed(Result<ContentPublisherSyncOutcome> result) =>
        result.Should().BeOfType<Result<ContentPublisherSyncOutcome>.Failure>().Subject.Error
            .Should().BeOfType<ContentPackageSyncError>().Subject;

    /// <summary>Records the uploads and refuses every one.</summary>
    private sealed class CountingUploads : IFileUploadsBroker
    {
        public List<UploadSpec> Specs { get; } = [];

        public Task<Result<FileModel>> UploadAsync(
            Stream content,
            UploadSpec spec,
            CancellationToken cancellationToken = default)
        {
            Specs.Add(spec);
            return Task.FromResult(Result<FileModel>.Fail(AppErrorFactory.ExternalUnavailable("No upload is expected.")));
        }
    }

    /// <summary>Answers as the fake Files does, with every hash in upper case.</summary>
    private sealed class UpperCaseHashFiles(IServiceProvider services) : IFileUploadsBroker, IFileStoreBroker
    {
        private readonly IFileUploadsBroker _uploads = services.GetRequiredService<IFileUploadsBroker>();
        private readonly IFileStoreBroker _inner = services.GetRequiredService<IFileStoreBroker>();

        public async Task<Result<FileModel>> UploadAsync(
            Stream content,
            UploadSpec spec,
            CancellationToken cancellationToken = default) =>
            Upper(await _uploads.UploadAsync(content, spec, cancellationToken));

        public async Task<Result<FileModel>> GetAsync(FileId id, CancellationToken cancellationToken = default) =>
            Upper(await _inner.GetAsync(id, cancellationToken));

        public Task<Result<FileContent>> OpenReadAsync(
            FileId id,
            ByteRange? range = null,
            CancellationToken cancellationToken = default) =>
            _inner.OpenReadAsync(id, range, cancellationToken);

        public Task<Result<FileContent>> OpenImageAsync(
            FileId id,
            string preset,
            CancellationToken cancellationToken = default) =>
            _inner.OpenImageAsync(id, preset, cancellationToken);

        public Task<Result<FilePage>> ListAsync(FileQuery query, CancellationToken cancellationToken = default) =>
            _inner.ListAsync(query, cancellationToken);

        public Task<Result<FileModel>> UpdateAsync(
            FileId id,
            FilePatch patch,
            CancellationToken cancellationToken = default) =>
            _inner.UpdateAsync(id, patch, cancellationToken);

        public Task<Result<FileModel>> DeleteAsync(FileId id, CancellationToken cancellationToken = default) =>
            _inner.DeleteAsync(id, cancellationToken);

        public Task<Result<FileModel>> RestoreAsync(FileId id, CancellationToken cancellationToken = default) =>
            _inner.RestoreAsync(id, cancellationToken);

        private static Result<FileModel> Upper(Result<FileModel> answer) => answer is Result<FileModel>.Success { Value: var file }
            ? Result<FileModel>.Ok(file with { Sha256 = file.Sha256!.ToUpperInvariant() })
            : answer;
    }
}
