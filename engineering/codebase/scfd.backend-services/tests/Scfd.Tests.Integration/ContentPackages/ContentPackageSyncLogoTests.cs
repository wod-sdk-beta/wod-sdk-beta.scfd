using System.Collections.Concurrent;
using System.Data.Common;
using System.Security.Cryptography;
using System.Text;
using AwesomeAssertions;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using WoD.Sdk.Beta.Be.Eca.ContentPackages.Models;
using WoD.Sdk.Beta.Be.Files;
using WoD.Sdk.Beta.Be.Files.Content;
using WoD.Sdk.Beta.Be.Files.Store;
using WoD.Sdk.Beta.Be.Files.Uploads;
using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Omd.Organizations.Models;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentPackages.Enums;
using WoD.Sdk.Beta.Be.Scfd.Module.Persistence;
using WoD.Sdk.Beta.Be.Scfd.Sources.Olx.Constants;
using WoD.Sdk.Beta.Be.Scfd.Sources.Olx.Declarations;

namespace Scfd.Tests.Integration.ContentPackages;

/// <summary>Logos are checked in Files before the transaction: kept, restored, replaced or a stop.</summary>
public sealed class ContentPackageSyncLogoTests
{
    private readonly FakeTimeProvider _clock = new(new DateTimeOffset(2026, 12, 14, 9, 0, 0, TimeSpan.Zero));

    [Fact]
    public async Task Sync_ShouldKeepTheStoredLogoAndUploadNothing_WhenTheFileHoldsTheSameBytes()
    {
        await using var connectionString = await SyncHost.CreateDatabaseAsync();
        await using var host = await SyncHost.StartAsync(connectionString, olx: true, afisha: true, _clock);
        await host.SyncedAsync();
        var uploadsAfterFirst = host.Parts.FileUploads.Uploads;
        var lookupsAfterFirst = host.Parts.FileStore.Lookups;
        var before = await ContentStoreProbe.AllRowsAsync(connectionString);
        _clock.Advance(TimeSpan.FromHours(1));

        var replay = await host.SyncedAsync();

        host.Parts.FileUploads.Uploads.Should().Be(uploadsAfterFirst);
        (host.Parts.FileStore.Lookups - lookupsAfterFirst).Should().Be(2, "each stored publisher's logo is verified once");
        replay.ContentPublishersUpdated.Should().Be(0);
        (await ContentStoreProbe.AllRowsAsync(connectionString)).Should().Equal(before);
    }

    [Fact]
    public async Task Sync_ShouldUploadTheNewBytesAndStoreTheNewFile_WhenTheDeclaredLogoChanged()
    {
        await using var connectionString = await SyncHost.CreateDatabaseAsync();
        Guid oldLogo;
        SyncHost first;
        await using (first = await SyncHost.StartAsync(connectionString, olx: true, afisha: false, _clock))
        {
            await first.SyncedAsync();
            oldLogo = await LogoOfAsync(connectionString);
        }

        await using var host = await SyncHost.StartAsync(connectionString, olx: false, afisha: false, _clock, first.Parts.Files,
            services => services.AddSingleton(WithChangedLogo()));

        var summary = await host.SyncedAsync();

        host.Parts.FileUploads.Uploads.Should().Be(1);
        summary.ContentPublishersUpdated.Should().Be(1);
        (await LogoOfAsync(connectionString)).Should().NotBe(oldLogo);
    }

    [Fact]
    public async Task Sync_ShouldUploadAgain_WhenFilesConfirmsTheStoredFileIsMissing()
    {
        await using var connectionString = await SyncHost.CreateDatabaseAsync();
        Guid oldLogo;
        await using (var first = await SyncHost.StartAsync(connectionString, olx: true, afisha: false, _clock))
        {
            await first.SyncedAsync();
            oldLogo = await LogoOfAsync(connectionString);
        }

        // A new host holds an empty Files store, so the stored file is confirmed missing.
        await using var host = await SyncHost.StartAsync(connectionString, olx: true, afisha: false, _clock);

        var summary = await host.SyncedAsync();

        host.Parts.FileUploads.Uploads.Should().Be(1);
        summary.ContentPublishersUpdated.Should().Be(1);
        (await LogoOfAsync(connectionString)).Should().NotBe(oldLogo);
    }

    [Theory]
    [InlineData("private")]
    [InlineData("expired")]
    [InlineData("unreadable")]
    [InlineData("corrupted")]
    public async Task Sync_ShouldUploadAgainOnce_WhenFilesNoLongerServesTheStoredFile(string lost)
    {
        await using var connectionString = await SyncHost.CreateDatabaseAsync();
        await using var host = await SyncHost.StartAsync(connectionString, olx: true, afisha: false, _clock);
        await host.SyncedAsync();
        var logo = await LogoOfAsync(connectionString);
        var other = new MemoryStream(Encoding.UTF8.GetBytes("<svg/>"));
        switch (lost)
        {
            case "private":
                await host.Parts.Files.Store.UpdateAsync(new FileId(logo), new FilePatch { Visibility = FileVisibility.Private });
                break;
            case "expired":
                await host.Parts.Files.Store.UpdateAsync(new FileId(logo), new FilePatch { ExpiresAtUtc = _clock.GetUtcNow() });
                break;
            case "unreadable":
                host.Parts.FileStore.OpenScript = id => id.Value == logo ? Result<FileContent>.Fail(FilesErrors.FileNotFound()) : null;
                break;
            default:
                host.Parts.FileStore.OpenScript = id => id.Value == logo
                    ? Result<FileContent>.Ok(new FileContent(other, "image/svg+xml", other.Length, other.Length, null))
                    : null;
                break;
        }

        _clock.Advance(TimeSpan.FromHours(1));
        var summary = await host.SyncedAsync();

        summary.ContentPublishersUpdated.Should().Be(1);
        var replacement = await LogoOfAsync(connectionString);
        replacement.Should().NotBe(logo);
        (await FileOfAsync(host, replacement)).Visibility.Should().Be(FileVisibility.Public);
        var before = await ContentStoreProbe.AllRowsAsync(connectionString);
        var uploads = host.Parts.FileUploads.Uploads;

        await host.SyncedAsync();

        host.Parts.FileUploads.Uploads.Should().Be(uploads);
        (await ContentStoreProbe.AllRowsAsync(connectionString)).Should().Equal(before);
    }

    [Fact]
    public async Task Sync_ShouldStopBeforeAnyWrite_WhenFilesCannotOpenAReplacementEither()
    {
        await using var connectionString = await SyncHost.CreateDatabaseAsync();
        await using var host = await SyncHost.StartAsync(connectionString, olx: true, afisha: false, _clock);
        await host.SyncedAsync();
        var before = await ContentStoreProbe.AllRowsAsync(connectionString);
        host.Parts.FileStore.OpenScript = _ => Result<FileContent>.Fail(FilesErrors.FileNotFound());

        var error = (await host.SyncAsync()).ShouldFail();

        error.StageType.Should().Be(ContentPackageSyncStageType.Logos);
        error.Type.Should().Be(AppErrorType.Conflict);
        (await ContentStoreProbe.AllRowsAsync(connectionString)).Should().Equal(before);
    }

    [Fact]
    public async Task Sync_ShouldStopBeforeAnyWrite_WhenTheDeclaredLogoChangedAndFilesCannotTakeTheUpload()
    {
        await using var connectionString = await SyncHost.CreateDatabaseAsync();
        SyncHost first;
        await using (first = await SyncHost.StartAsync(connectionString, olx: true, afisha: false, _clock))
            await first.SyncedAsync();
        await using var host = await SyncHost.StartAsync(connectionString, olx: false, afisha: false, _clock, first.Parts.Files,
            services => services.AddSingleton(WithChangedLogo()));
        host.Parts.FileUploads.Failure = AppErrorFactory.ExternalUnavailable("Files is down.");
        var before = await ContentStoreProbe.AllRowsAsync(connectionString);

        var error = (await host.SyncAsync()).ShouldFail();

        error.StageType.Should().Be(ContentPackageSyncStageType.Logos);
        error.Type.Should().Be(AppErrorType.ExternalUnavailable);
        (await ContentStoreProbe.AllRowsAsync(connectionString)).Should().Equal(before);
    }

    [Fact]
    public async Task Sync_ShouldRestoreTheStoredLogoAndUploadNothing_WhenItsFileWasDeleted()
    {
        await using var connectionString = await SyncHost.CreateDatabaseAsync();
        await using var host = await SyncHost.StartAsync(connectionString, olx: true, afisha: true, _clock);
        await host.SyncedAsync();
        var logo = await LogoOfAsync(connectionString);
        await DeleteFileAsync(host, logo);
        var uploadsAfterFirst = host.Parts.FileUploads.Uploads;
        var before = await ContentStoreProbe.AllRowsAsync(connectionString);
        _clock.Advance(TimeSpan.FromHours(1));

        await host.SyncedAsync();

        (await FileOfAsync(host, logo)).DeletedAtUtc.Should().BeNull();
        host.Parts.FileUploads.Uploads.Should().Be(uploadsAfterFirst);
        (await ContentStoreProbe.AllRowsAsync(connectionString)).Should().Equal(before, "the publisher keeps the restored file's id");
    }

    [Fact]
    public async Task Sync_ShouldRestoreTheUploadedFile_WhenAFreshDatabaseMeetsTheSameLogoDeleted()
    {
        await using var earlierConnectionString = await SyncHost.CreateDatabaseAsync();
        await using var earlier = await SyncHost.StartAsync(earlierConnectionString, olx: true, afisha: false, _clock);
        await earlier.SyncedAsync();
        var logo = await LogoOfAsync(earlierConnectionString);
        await DeleteFileAsync(earlier, logo);
        await using var connectionString = await SyncHost.CreateDatabaseAsync();
        await using var host = await SyncHost.StartAsync(connectionString, olx: true, afisha: false, _clock, earlier.Parts.Files);

        await host.SyncedAsync();

        host.Parts.FileUploads.Uploads.Should().Be(1, "a publisher without a stored row uploads its logo");
        (await LogoOfAsync(connectionString)).Should().Be(logo, "Files answers the replayed upload with the deleted file");
        (await FileOfAsync(host, logo)).DeletedAtUtc.Should().BeNull();
    }

    [Fact]
    public async Task Sync_ShouldUploadAgain_WhenAFirstUploadIsAnsweredWithAnExpiredFile()
    {
        await using var earlierConnectionString = await SyncHost.CreateDatabaseAsync();
        await using var earlier = await SyncHost.StartAsync(earlierConnectionString, olx: true, afisha: false, _clock);
        await earlier.SyncedAsync();
        var dead = await LogoOfAsync(earlierConnectionString);
        await earlier.Parts.Files.Store.UpdateAsync(new FileId(dead), new FilePatch { ExpiresAtUtc = _clock.GetUtcNow() });
        _clock.Advance(TimeSpan.FromHours(1));
        await using var connectionString = await SyncHost.CreateDatabaseAsync();
        await using var host = await SyncHost.StartAsync(connectionString, olx: true, afisha: false, _clock, earlier.Parts.Files);

        await host.SyncedAsync();

        host.Parts.FileUploads.Uploads.Should().Be(2, "the first answer is the expired file the earlier database uploaded");
        var logo = await LogoOfAsync(connectionString);
        logo.Should().NotBe(dead);
        (await FileOfAsync(host, logo)).Visibility.Should().Be(FileVisibility.Public);
        var before = await ContentStoreProbe.AllRowsAsync(connectionString);
        await host.SyncedAsync();
        host.Parts.FileUploads.Uploads.Should().Be(2);
        (await ContentStoreProbe.AllRowsAsync(connectionString)).Should().Equal(before);
    }

    [Fact]
    public async Task Sync_ShouldStopBeforeAnyWrite_WhenFilesDoesNotServeAFirstUpload()
    {
        await using var connectionString = await SyncHost.CreateDatabaseAsync();
        await using var host = await SyncHost.StartAsync(connectionString, olx: true, afisha: false, _clock);
        host.Parts.FileStore.OpenScript = _ => Result<FileContent>.Fail(FilesErrors.FileNotFound());
        var before = await ContentStoreProbe.AllRowsAsync(connectionString);

        var error = (await host.SyncAsync()).ShouldFail();

        error.StageType.Should().Be(ContentPackageSyncStageType.Logos);
        error.Type.Should().Be(AppErrorType.Conflict);
        error.ContentPublisherKey.Should().Be(new OrganizationKey(OlxConstants.OrganizationKey));
        host.Parts.Events.SyncEvents.Should().ContainSingle().Which.Properties["Failures"].Should().Be("-:Cause:Conflict:LogoUnserved");
        (await ContentStoreProbe.AllRowsAsync(connectionString)).Should().Equal(before);
    }

    [Fact]
    public async Task Sync_ShouldStopBeforeAnyWrite_WhenADeletedLogoCannotBeRestored()
    {
        await using var connectionString = await SyncHost.CreateDatabaseAsync();
        await using var host = await SyncHost.StartAsync(connectionString, olx: true, afisha: true, _clock);
        var first = await host.SyncedAsync();
        await DeleteFileAsync(host, await LogoOfAsync(connectionString));
        host.Parts.FileStore.RestoreFailure = AppErrorFactory.ExternalUnavailable("Files refused the restore.");
        var before = await ContentStoreProbe.AllRowsAsync(connectionString);
        host.Parts.Sql.Reset();

        var error = (await host.SyncAsync()).ShouldFail();

        error.StageType.Should().Be(ContentPackageSyncStageType.Logos);
        error.Type.Should().Be(AppErrorType.ExternalUnavailable);
        error.ContentPublisherKey.Should().Be(new OrganizationKey(OlxConstants.OrganizationKey));
        host.Parts.Sql.Statements.Should().NotContain(statement => statement.Sql.Contains("pg_advisory", StringComparison.Ordinal)
            || statement.Sql.Contains("INSERT", StringComparison.Ordinal) || statement.Sql.Contains("UPDATE", StringComparison.Ordinal));
        (await ContentStoreProbe.AllRowsAsync(connectionString)).Should().Equal(before);
        host.Eligible.Ids.Should().BeEquivalentTo(first.AcceptedContentSourceIds);
    }

    [Fact]
    public async Task Sync_ShouldMakeItsLastFilesCallBeforeItsTransactionBegins_WhenItLooksUpRestoresAndUploads()
    {
        await using var connectionString = await SyncHost.CreateDatabaseAsync();
        await using var earlier = await SyncHost.StartAsync(connectionString, olx: true, afisha: false, _clock);
        await earlier.SyncedAsync();
        await DeleteFileAsync(earlier, await LogoOfAsync(connectionString));
        ConcurrentQueue<string> order = new();
        await using var host = await SyncHost.StartAsync(connectionString, olx: true, afisha: true, _clock, earlier.Parts.Files,
            services => services.ConfigureDbContext<ScfdDbContext>(options => options.AddInterceptors(new BeginRecorder(order))));
        host.Parts.FileStore.Called = () => order.Enqueue("files");
        host.Parts.FileUploads.Called = () => order.Enqueue("files");
        order.Clear();

        await host.SyncedAsync();

        order.Should().Equal(["files", "files", "files", "files", "files", "begun"], "no Files call may hold the transaction open");
    }

    [Fact]
    public async Task Sync_ShouldStopWithoutAnUpload_WhenTheLogoLookupFailsForAnotherReason()
    {
        await using var connectionString = await SyncHost.CreateDatabaseAsync();
        await using var host = await SyncHost.StartAsync(connectionString, olx: true, afisha: true, _clock);
        var first = await host.SyncedAsync();
        var uploadsAfterFirst = host.Parts.FileUploads.Uploads;
        var before = await ContentStoreProbe.AllRowsAsync(connectionString);
        host.Parts.FileStore.Script = _ => Result<WoD.Sdk.Beta.Be.Files.Store.FileModel>.Fail(AppErrorFactory.ExternalUnavailable("Files is down."));
        host.Parts.Sql.Reset();

        var error = (await host.SyncAsync()).ShouldFail();

        error.StageType.Should().Be(ContentPackageSyncStageType.Logos);
        error.Type.Should().Be(AppErrorType.ExternalUnavailable);
        error.ContentPublisherKey.Should().Be(new OrganizationKey(OlxConstants.OrganizationKey));
        host.Parts.FileUploads.Uploads.Should().Be(uploadsAfterFirst, "an outage is not a missing file");
        host.Parts.Sql.Statements.Should().NotContain(statement => statement.Sql.Contains("pg_advisory", StringComparison.Ordinal)
            || statement.Sql.Contains("INSERT", StringComparison.Ordinal) || statement.Sql.Contains("UPDATE", StringComparison.Ordinal));
        (await ContentStoreProbe.AllRowsAsync(connectionString)).Should().Equal(before);
        host.Eligible.Ids.Should().BeEquivalentTo(first.AcceptedContentSourceIds);
    }

    [Fact]
    public async Task Sync_ShouldStopWithoutAnUpload_WhenTheLogoLookupIsRefused()
    {
        await using var connectionString = await SyncHost.CreateDatabaseAsync();
        await using var host = await SyncHost.StartAsync(connectionString, olx: true, afisha: true, _clock);
        var first = await host.SyncedAsync();
        var uploadsAfterFirst = host.Parts.FileUploads.Uploads;
        var before = await ContentStoreProbe.AllRowsAsync(connectionString);
        host.Parts.FileStore.Script = _ => Result<FileModel>.Fail(AppErrorFactory.Forbidden("Files refused the lookup."));
        host.Parts.Sql.Reset();

        var error = (await host.SyncAsync()).ShouldFail();

        error.StageType.Should().Be(ContentPackageSyncStageType.Logos);
        error.Type.Should().Be(AppErrorType.Forbidden);
        error.ContentPublisherKey.Should().Be(new OrganizationKey(OlxConstants.OrganizationKey));
        host.Parts.FileUploads.Uploads.Should().Be(uploadsAfterFirst, "a refusal is not a missing file");
        host.Parts.Sql.Statements.Should().NotContain(statement => statement.Sql.Contains("pg_advisory", StringComparison.Ordinal)
            || statement.Sql.Contains("INSERT", StringComparison.Ordinal) || statement.Sql.Contains("UPDATE", StringComparison.Ordinal));
        (await ContentStoreProbe.AllRowsAsync(connectionString)).Should().Equal(before);
        host.Eligible.Ids.Should().BeEquivalentTo(first.AcceptedContentSourceIds);
    }

    [Fact]
    public async Task Sync_ShouldStopBeforeAnyWrite_WhenTheLogoUploadFails()
    {
        await using var connectionString = await SyncHost.CreateDatabaseAsync();
        await using var host = await SyncHost.StartAsync(connectionString, olx: true, afisha: true, _clock);
        host.Parts.FileUploads.Failure = AppErrorFactory.ExternalUnavailable("Files refused the upload.");
        var before = await ContentStoreProbe.AllRowsAsync(connectionString);

        var error = (await host.SyncAsync()).ShouldFail();

        error.StageType.Should().Be(ContentPackageSyncStageType.Logos);
        error.ContentPublisherKey.Should().Be(new OrganizationKey(OlxConstants.OrganizationKey));
        host.Parts.Sql.Statements.Should().NotContain(statement => statement.Sql.Contains("pg_advisory", StringComparison.Ordinal)
            || statement.Sql.Contains("INSERT", StringComparison.Ordinal) || statement.Sql.Contains("UPDATE", StringComparison.Ordinal));
        (await ContentStoreProbe.AllRowsAsync(connectionString)).Should().Equal(before);
        host.Eligible.Ids.Should().BeEmpty();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Sync_ShouldStopAndRestoreNothing_WhenTheUploadAnswersWithOtherBytes(bool isDeleted)
    {
        await using var connectionString = await SyncHost.CreateDatabaseAsync();
        await using var host = await SyncHost.StartAsync(connectionString, olx: true, afisha: false, _clock);
        var publisher = OlxContentPackage.Declaration.ContentPublishers[0];
        var hash = Convert.ToHexStringLower(SHA256.HashData(publisher.Logo.Content.Span));
        using var content = new MemoryStream(Encoding.UTF8.GetBytes("<svg xmlns=\"http://www.w3.org/2000/svg\" id=\"other\"/>"));
        var other = (await host.Parts.Files.Uploads.UploadAsync(content, new UploadSpec
        {
            Name = "other.svg",
            ContentType = publisher.Logo.ContentType,
            Visibility = FileVisibility.Public,
            IdempotencyKey = $"eca:content-publisher-logo:{publisher.Key.Value}:{hash}",
        })).Should().BeOfType<Result<FileModel>.Success>().Subject.Value;
        if (isDeleted)
            await DeleteFileAsync(host, other.Id.Value);

        var error = (await host.SyncAsync()).ShouldFail();

        error.StageType.Should().Be(ContentPackageSyncStageType.Logos);
        error.Type.Should().Be(AppErrorType.Conflict);
        error.ContentPublisherKey.Should().Be(publisher.Key);
        error.Cause!.Message.Should().Contain(publisher.Key.Value).And.Contain(other.Id.Value.ToString());
        host.Parts.Events.SyncEvents.Should().ContainSingle().Which.Properties["Failures"].Should().Be("-:Cause:Conflict:LogoMismatch");
        (await FileOfAsync(host, other.Id.Value)).DeletedAtUtc.HasValue.Should().Be(isDeleted);
        (await ContentStoreProbe.ScalarAsync<long>(connectionString, "SELECT count(*) FROM scfd.content_publishers")).Should().Be(0);
    }

    private static ContentPackageDeclaration WithChangedLogo()
    {
        return OlxContentPackage.Declaration with
        {
            ContentPublishers =
            [
                OlxContentPackage.Declaration.ContentPublishers[0] with
                {
                    Logo = new FileContentSpec { ContentType = "image/svg+xml", Content = Encoding.UTF8.GetBytes("<svg xmlns=\"http://www.w3.org/2000/svg\" id=\"new\"/>") },
                },
            ],
        };
    }

    private static Task<Guid> LogoOfAsync(string connectionString)
    {
        return ContentStoreProbe.ScalarAsync<Guid>(connectionString, "SELECT logo_file_id FROM scfd.content_publishers WHERE key = @key", ("key", OlxConstants.OrganizationKey));
    }

    private static async Task DeleteFileAsync(SyncHost host, Guid id)
    {
        (await host.Parts.Files.Store.DeleteAsync(new FileId(id))).Should().BeOfType<Result<FileModel>.Success>();
    }

    private static async Task<FileModel> FileOfAsync(SyncHost host, Guid id)
    {
        return (await host.Parts.Files.Store.GetAsync(new FileId(id))).Should().BeOfType<Result<FileModel>.Success>().Subject.Value;
    }

    private sealed class BeginRecorder(ConcurrentQueue<string> order) : DbTransactionInterceptor
    {
        public override ValueTask<DbTransaction> TransactionStartedAsync(
            DbConnection connection,
            TransactionEndEventData eventData,
            DbTransaction result,
            CancellationToken cancellationToken = default)
        {
            order.Enqueue("begun");

            return ValueTask.FromResult(result);
        }
    }
}
