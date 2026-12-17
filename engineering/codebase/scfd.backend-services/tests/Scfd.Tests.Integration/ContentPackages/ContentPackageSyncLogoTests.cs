using System.Text;
using AwesomeAssertions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using WoD.Sdk.Beta.Be.Eca.ContentPackages.Models;
using WoD.Sdk.Beta.Be.Files.Content;
using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Omd.Organizations.Models;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentPackages.Enums;
using WoD.Sdk.Beta.Be.Scfd.Sources.Olx.Constants;
using WoD.Sdk.Beta.Be.Scfd.Sources.Olx.Declarations;

namespace Scfd.Tests.Integration.ContentPackages;

/// <summary>Logos are checked in Files before the transaction: kept, replaced or a stop, never a guess.</summary>
public sealed class ContentPackageSyncLogoTests
{
    private readonly FakeTimeProvider clock = new(new DateTimeOffset(2026, 12, 14, 9, 0, 0, TimeSpan.Zero));

    [Fact]
    public async Task Sync_ShouldKeepTheStoredLogoAndUploadNothing_WhenTheFileHoldsTheSameBytes()
    {
        var connectionString = await SyncHost.CreateDatabaseAsync();
        await using var host = await SyncHost.StartAsync(connectionString, olx: true, afisha: true, clock);
        await host.SyncedAsync();
        var uploadsAfterFirst = host.Parts.FileUploads.Uploads;
        var lookupsAfterFirst = host.Parts.FileStore.Lookups;
        var before = await ContentStoreProbe.AllRowsAsync(connectionString);
        clock.Advance(TimeSpan.FromHours(1));

        var replay = await host.SyncedAsync();

        host.Parts.FileUploads.Uploads.Should().Be(uploadsAfterFirst);
        (host.Parts.FileStore.Lookups - lookupsAfterFirst).Should().Be(2, "each stored publisher's logo is verified once");
        replay.ContentPublishersUpdated.Should().Be(0);
        (await ContentStoreProbe.AllRowsAsync(connectionString)).Should().Equal(before);
    }

    [Fact]
    public async Task Sync_ShouldUploadTheNewBytesAndStoreTheNewFile_WhenTheDeclaredLogoChanged()
    {
        var connectionString = await SyncHost.CreateDatabaseAsync();
        Guid oldLogo;
        SyncHost first;
        await using (first = await SyncHost.StartAsync(connectionString, olx: true, afisha: false, clock))
        {
            await first.SyncedAsync();
            oldLogo = await LogoOfAsync(connectionString);
        }

        var changed = OlxContentPackage.Declaration with
        {
            ContentPublishers =
            [
                OlxContentPackage.Declaration.ContentPublishers[0] with
                {
                    Logo = new FileContentSpec { ContentType = "image/svg+xml", Content = Encoding.UTF8.GetBytes("<svg xmlns=\"http://www.w3.org/2000/svg\" id=\"new\"/>") },
                },
            ],
        };
        await using var host = await SyncHost.StartAsync(connectionString, olx: false, afisha: false, clock, first.Parts.Files,
            services => services.AddSingleton(changed));

        var summary = await host.SyncedAsync();

        host.Parts.FileUploads.Uploads.Should().Be(1);
        summary.ContentPublishersUpdated.Should().Be(1);
        summary.ContentPublishersRestored.Should().Be(0);
        (await LogoOfAsync(connectionString)).Should().NotBe(oldLogo);
    }

    [Fact]
    public async Task Sync_ShouldUploadAgain_WhenFilesConfirmsTheStoredFileIsMissing()
    {
        var connectionString = await SyncHost.CreateDatabaseAsync();
        Guid oldLogo;
        await using (var first = await SyncHost.StartAsync(connectionString, olx: true, afisha: false, clock))
        {
            await first.SyncedAsync();
            oldLogo = await LogoOfAsync(connectionString);
        }

        // A new host holds an empty Files store, so the stored file is confirmed missing.
        await using var host = await SyncHost.StartAsync(connectionString, olx: true, afisha: false, clock);

        var summary = await host.SyncedAsync();

        host.Parts.FileUploads.Uploads.Should().Be(1);
        summary.ContentPublishersUpdated.Should().Be(1);
        (await LogoOfAsync(connectionString)).Should().NotBe(oldLogo);
    }

    [Fact]
    public async Task Sync_ShouldStopWithoutAnUpload_WhenTheLogoLookupFailsForAnotherReason()
    {
        var connectionString = await SyncHost.CreateDatabaseAsync();
        await using var host = await SyncHost.StartAsync(connectionString, olx: true, afisha: true, clock);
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
    public async Task Sync_ShouldStopBeforeAnyWrite_WhenTheLogoUploadFails()
    {
        var connectionString = await SyncHost.CreateDatabaseAsync();
        await using var host = await SyncHost.StartAsync(connectionString, olx: true, afisha: true, clock);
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

    private static Task<Guid> LogoOfAsync(string connectionString) =>
        ContentStoreProbe.ScalarAsync<Guid>(connectionString, "SELECT logo_file_id FROM scfd.content_publishers WHERE key = @key", ("key", OlxConstants.OrganizationKey));
}
