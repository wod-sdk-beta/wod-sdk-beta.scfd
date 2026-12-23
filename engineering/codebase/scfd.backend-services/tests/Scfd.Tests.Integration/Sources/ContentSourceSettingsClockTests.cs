using AwesomeAssertions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using Scfd.Tests.Integration.ContentPackages;
using WoD.Sdk.Beta.Be.Foundation.Time;

namespace Scfd.Tests.Integration.Sources;

/// <summary>The settings a sync gives a new source carry the same clock as the source itself.</summary>
public sealed class ContentSourceSettingsClockTests
{
    [Fact]
    public async Task Sync_ShouldStampTheSettingsByTheClockThatStampsTheSource()
    {
        await using var connectionString = await SyncHost.CreateDatabaseAsync();
        var now = new DateTimeOffset(2026, 12, 14, 9, 0, 0, TimeSpan.Zero);
        // The provider under the clock answers another time, so a row stamped by it shows.
        await using var host = await SyncHost.StartAsync(connectionString, olx: false, afisha: true, new FakeTimeProvider(now.AddDays(1)),
            configure: services => services.AddSingleton<IUtcClock>(new UtcClock(new FakeTimeProvider(now))));

        (await host.SyncedAsync()).ContentSourcesAdded.Should().Be(1);

        (await ContentStoreProbe.ScalarAsync<long>(connectionString, """
            SELECT count(*) FROM scfd.content_sources source JOIN scfd.content_source_settings settings ON settings.content_source_id=source.id
            WHERE source.created_at=@now AND settings.created_at=@now AND settings.updated_at=@now AND settings.state_since=@now
            """, ("now", now))).Should().Be(1);
    }
}
