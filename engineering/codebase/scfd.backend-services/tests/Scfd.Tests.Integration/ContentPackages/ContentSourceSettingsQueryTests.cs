using AwesomeAssertions;
using Microsoft.Extensions.Time.Testing;
using WoD.Sdk.Beta.Be.Scfd.Module.Sources.Repositories;
using WoD.Sdk.Beta.Be.Scfd.Sources.Olx.Constants;
using WoD.Sdk.Beta.Be.ScfdAdapters.Afisha.Declarations;

namespace Scfd.Tests.Integration.ContentPackages;

/// <summary>The settings query the sync hook uses to find a stored source without a settings row.</summary>
public sealed class ContentSourceSettingsQueryTests
{
    private readonly FakeTimeProvider clock = new(new DateTimeOffset(2026, 12, 14, 9, 0, 0, TimeSpan.Zero));

    [Fact]
    public async Task ListContentSourceIdsWithoutSettingsAsync_ShouldAnswerTheSourcesWithoutARow_InOneQuery()
    {
        await using var connectionString = await SyncHost.CreateDatabaseAsync();
        await using var host = await SyncHost.StartAsync(connectionString, olx: true, afisha: true, clock);
        await host.SyncedAsync();
        var olx = await ContentStoreProbe.ScalarAsync<Guid>(connectionString, "SELECT id FROM scfd.content_sources WHERE key = @key", ("key", OlxConstants.SourceKey));
        var afisha = await ContentStoreProbe.ScalarAsync<Guid>(connectionString, "SELECT id FROM scfd.content_sources WHERE key = @key", ("key", AfishaContentPackage.SourceKey));
        await ContentStoreProbe.ExecuteAsync(connectionString, "DELETE FROM scfd.content_source_settings WHERE content_source_id = @id", ("id", olx));
        host.Parts.Sql.Reset();

        var missing = await host.RunAsync<IContentSourceSettingsRepository, IReadOnlyList<Guid>>(
            repository => repository.ListContentSourceIdsWithoutSettingsAsync([olx, afisha]));

        missing.Should().Equal(olx);
        host.Parts.Sql.Statements.Should().ContainSingle();
    }

    [Fact]
    public async Task ListContentSourceIdsWithoutSettingsAsync_ShouldAnswerNothingAndRunNoQuery_WhenNoSourceIsGiven()
    {
        await using var connectionString = await SyncHost.CreateDatabaseAsync();
        await using var host = await SyncHost.StartAsync(connectionString, olx: true, afisha: false, clock);
        host.Parts.Sql.Reset();

        var missing = await host.RunAsync<IContentSourceSettingsRepository, IReadOnlyList<Guid>>(
            repository => repository.ListContentSourceIdsWithoutSettingsAsync([]));

        missing.Should().BeEmpty();
        host.Parts.Sql.Statements.Should().BeEmpty();
    }
}
