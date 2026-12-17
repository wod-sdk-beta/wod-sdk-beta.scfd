using AwesomeAssertions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Time.Testing;
using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Sources.Olx.Constants;
using WoD.Sdk.Beta.Be.Scfd.Sources.Olx.Declarations;

namespace Scfd.Tests.Integration.ContentPackages;

/// <summary>The sync boundary reports each outcome as one event, with codes and counts and no error text.</summary>
public sealed class ContentPackageSyncLoggingTests
{
    private readonly FakeTimeProvider clock = new(new DateTimeOffset(2026, 12, 14, 9, 0, 0, TimeSpan.Zero));

    [Fact]
    public async Task Sync_ShouldLogOneInformationEventWithTheCounts_OnEverySuccessfulSync()
    {
        var connectionString = await SyncHost.CreateDatabaseAsync();
        await using var host = await SyncHost.StartAsync(connectionString, olx: true, afisha: true, clock);

        await host.SyncedAsync();
        var first = host.Parts.Events.SyncEvents.Should().ContainSingle().Subject;

        first.Id.Should().Be(2102);
        first.Level.Should().Be(LogLevel.Information);
        first.Properties["PublisherInsertedCount"].Should().Be(2);
        first.Properties["SourceInsertedCount"].Should().Be(2);
        first.Properties["PublisherUpdatedCount"].Should().Be(0);
        first.Properties["SourceRestoredCount"].Should().Be(0);
        first.Properties.Should().ContainKey("ElapsedMs");

        await host.SyncedAsync();

        host.Parts.Events.SyncEvents.Should().HaveCount(2);
        host.Parts.Events.SyncEvents[1].Properties["PublisherInsertedCount"].Should().Be(0);
    }

    [Fact]
    public async Task Sync_ShouldLogOneErrorEventWithTheStageKeyTypeAndCodes_AndNoErrorText_WhenARangeFails()
    {
        var connectionString = await SyncHost.CreateDatabaseAsync();
        await using var host = await SyncHost.StartAsync(connectionString, olx: true, afisha: true, clock);
        await host.SyncedAsync();
        await ContentStoreProbe.ExecuteAsync(connectionString, "UPDATE scfd.content_sources SET url = 'https://moved.example/' WHERE key = @key", ("key", OlxConstants.SourceKey));
        var eventsBefore = host.Parts.Events.SyncEvents.Count;

        var error = (await host.SyncAsync()).ShouldFail();

        var logged = host.Parts.Events.SyncEvents.Skip(eventsBefore).Should().ContainSingle().Subject;
        logged.Id.Should().Be(2103);
        logged.Level.Should().Be(LogLevel.Error);
        logged.Properties["Phase"].ToString().Should().Be("Sources");
        logged.Properties["ContentSourceKey"].Should().Be(OlxConstants.SourceKey);
        logged.Properties["ContentPublisherKey"].Should().Be(OlxConstants.OrganizationKey);
        logged.Properties["ErrorType"].ToString().Should().Be("Conflict");
        logged.Properties["FailureCount"].Should().Be(1);
        logged.Properties["Failures"].Should().BeOfType<string>().Which.Should().MatchRegex("^\\d+:Write:Conflict:$");
        foreach (var failure in error.Failures)
            logged.Message.Should().NotContain(failure.Error.Message);
        logged.Message.Should().NotContain("moved.example").And.NotContain("declares a new");
        logged.Exception.Should().BeNull();
    }

    [Fact]
    public async Task Sync_ShouldKeepAnErrorMessageOutOfTheEvent_WhenFilesFailsWithAMarker()
    {
        var connectionString = await SyncHost.CreateDatabaseAsync();
        await using var host = await SyncHost.StartAsync(connectionString, olx: true, afisha: false, clock);
        host.Parts.FileUploads.Failure = AppErrorFactory.ExternalUnavailable("planted-marker-7f3a");

        (await host.SyncAsync()).ShouldFail();

        var logged = host.Parts.Events.SyncEvents.Should().ContainSingle().Subject;
        logged.Properties["Phase"].ToString().Should().Be("Logos");
        logged.Properties["ContentPublisherKey"].Should().Be(OlxConstants.OrganizationKey);
        logged.Message.Should().NotContain("planted-marker-7f3a");
        logged.Properties.Values.Select(value => value?.ToString()).Should().NotContain(value => value != null && value.Contains("planted-marker-7f3a"));
    }

    [Fact]
    public async Task Sync_ShouldLogTheCompositionCodes_WhenTheDeclarationsBreakARule()
    {
        var connectionString = await SyncHost.CreateDatabaseAsync();
        await using var host = await SyncHost.StartAsync(connectionString, olx: true, afisha: false, clock, configure: services =>
            services.AddSingleton(OlxContentPackage.Declaration with { }));

        (await host.SyncAsync()).ShouldFail();

        var logged = host.Parts.Events.SyncEvents.Should().ContainSingle().Subject;
        logged.Properties["Phase"].ToString().Should().Be("Composition");
        logged.Properties["Failures"]!.ToString().Should().StartWith("-:Cause:Validation:").And.Contain("DuplicatePublisherKey");
    }

    [Fact]
    public async Task Sync_ShouldLogAtMostTenFailures_AndTheTotalCount()
    {
        var connectionString = await SyncHost.CreateDatabaseAsync();
        await using var host = await SyncHost.StartAsync(connectionString, olx: false, afisha: false, clock, configure: services =>
        {
            for (var index = 0; index < 12; index++)
                services.AddSingleton(PackageSamples.Package([PackageSamples.Publisher($"market_{index:D2}", string.Empty)], []));
        });

        var error = (await host.SyncAsync()).ShouldFail();

        error.Failures.Should().HaveCount(12);
        var logged = host.Parts.Events.SyncEvents.Should().ContainSingle().Subject;
        logged.Properties["Phase"].ToString().Should().Be("Publishers");
        logged.Properties["FailureCount"].Should().Be(12);
        logged.Properties["Failures"]!.ToString()!.Split(';').Should().HaveCount(10);
        logged.Properties["ContentPublisherKey"].Should().Be("market_00");
    }
}
