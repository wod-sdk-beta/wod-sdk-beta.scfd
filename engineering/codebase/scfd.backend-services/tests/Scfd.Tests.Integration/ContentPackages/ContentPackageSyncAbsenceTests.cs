using AwesomeAssertions;
using Microsoft.Extensions.Time.Testing;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentPackages.Models;
using WoD.Sdk.Beta.Be.Scfd.Module.Sources.Repositories;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.Scfd.Sources.Olx.Constants;
using WoD.Sdk.Beta.Be.ScfdAdapters.Afisha.Declarations;

namespace Scfd.Tests.Integration.ContentPackages;

/// <summary>A registry the host does not load stays as stored but cannot run, until its return reuses its ids.</summary>
public sealed class ContentPackageSyncAbsenceTests
{
    private const string CatalogKey = "test.absent";

    private readonly FakeTimeProvider clock = new(new DateTimeOffset(2026, 12, 14, 9, 0, 0, TimeSpan.Zero));

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Sync_ShouldLeaveEveryRowOfTheAbsentRegistryUntouched_AndReuseItsIdsAndSettingsWhenItReturns(bool olxIsAbsent)
    {
        var (absentPublisher, absentSource, presentSource) = olxIsAbsent
            ? (OlxConstants.OrganizationKey, OlxConstants.SourceKey, AfishaContentPackage.SourceKey)
            : (AfishaContentPackage.OrganizationKey, AfishaContentPackage.SourceKey, OlxConstants.SourceKey);
        await using var connectionString = await SyncHost.CreateDatabaseAsync();
        ContentPackageSyncSummary first;
        SyncHost both;
        await using (both = await SyncHost.StartAsync(connectionString, olx: true, afisha: true, clock))
        {
            first = await both.SyncedAsync();
            await SetOperatorStateAsync(both, connectionString, absentSource);
        }

        var absentBefore = await ContentStoreProbe.RowVersionsOwnedByAsync(connectionString, absentPublisher, absentSource, CatalogKey);
        absentBefore.Should().Contain(row => row.StartsWith("content_source_settings|") && row.Contains("\"manual\""), "the operator's setting is stored");
        absentBefore.Should().Contain(row => row.StartsWith("catalog_sources|"), "the operator's switch is stored");
        var everythingBefore = await ContentStoreProbe.AllRowVersionsAsync(connectionString);
        var absentId = await ContentStoreProbe.ScalarAsync<Guid>(connectionString, "SELECT id FROM scfd.content_sources WHERE key = @key", ("key", absentSource));
        var presentId = await ContentStoreProbe.ScalarAsync<Guid>(connectionString, "SELECT id FROM scfd.content_sources WHERE key = @key", ("key", presentSource));
        clock.Advance(TimeSpan.FromHours(1));

        await using (var present = await SyncHost.StartAsync(connectionString, olx: !olxIsAbsent, afisha: olxIsAbsent, clock, both.Parts.Files))
        {
            var summary = await present.SyncedAsync();

            summary.Should().BeEquivalentTo(new ContentPackageSyncSummary { AcceptedContentSourceIds = [presentId] });
            present.Eligible.Ids.Should().BeEquivalentTo([presentId], "the absent source cannot run on this host");
            (await ContentStoreProbe.RowVersionsOwnedByAsync(connectionString, absentPublisher, absentSource, CatalogKey)).Should().Equal(absentBefore);
            (await ContentStoreProbe.AllRowVersionsAsync(connectionString)).Should().Equal(everythingBefore);
        }

        clock.Advance(TimeSpan.FromHours(1));
        await using var returned = await SyncHost.StartAsync(connectionString, olx: true, afisha: true, clock, both.Parts.Files);
        var back = await returned.SyncedAsync();

        back.Should().BeEquivalentTo(new ContentPackageSyncSummary { AcceptedContentSourceIds = first.AcceptedContentSourceIds });
        back.AcceptedContentSourceIds.Should().Contain(absentId);
        returned.Eligible.Ids.Should().BeEquivalentTo(first.AcceptedContentSourceIds, "the returned source can run again under the same id");
        (await ContentStoreProbe.RowVersionsOwnedByAsync(connectionString, absentPublisher, absentSource, CatalogKey)).Should().Equal(absentBefore);
        (await ContentStoreProbe.AllRowVersionsAsync(connectionString)).Should().Equal(everythingBefore);
    }

    private async Task SetOperatorStateAsync(SyncHost host, string connectionString, string sourceKey)
    {
        await ContentStoreProbe.ExecuteAsync(connectionString,
            "INSERT INTO scfd.catalog_sources (key, is_turned_on, updated_at, updated_by) VALUES (@key, true, now(), 'operator')", ("key", CatalogKey));
        var id = await ContentStoreProbe.ScalarAsync<Guid>(connectionString,
            "SELECT id FROM scfd.content_sources WHERE key = @key", ("key", sourceKey));
        (await host.RunAsync<IContentSourceSettingsRepository, Result>(repository =>
            repository.UpdateModelProcessingModeAsync(id, ModelProcessingModeType.Manual, clock.GetUtcNow()))).IsSuccess.Should().BeTrue();
        await ContentStoreProbe.ExecuteAsync(connectionString,
            "UPDATE scfd.content_source_settings SET catalog_key = @key WHERE content_source_id = @id", ("key", CatalogKey), ("id", id));
    }
}
