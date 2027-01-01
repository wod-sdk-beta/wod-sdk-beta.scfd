using System.Text;
using AwesomeAssertions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Time.Testing;
using WoD.Sdk.Beta.Be.Eca.ContentPackages.Models;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Models;
using WoD.Sdk.Beta.Be.Files.Content;
using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentPackages.Enums;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentPackages.Models;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentPackages.Services;
using WoD.Sdk.Beta.Be.Scfd.Sources.Olx.Constants;
using WoD.Sdk.Beta.Be.Scfd.Sources.Olx.Declarations;

namespace Scfd.Tests.Integration.ContentPackages;

/// <summary>The sync boundary reports each outcome as one event, with codes and counts and no error text.</summary>
public sealed class ContentPackageSyncLoggingTests
{
    private readonly FakeTimeProvider _clock = new(new DateTimeOffset(2026, 12, 14, 9, 0, 0, TimeSpan.Zero));

    [Fact]
    public async Task Sync_ShouldLogOneInformationEventWithTheCounts_OnEverySuccessfulSync()
    {
        await using var connectionString = await SyncHost.CreateDatabaseAsync();
        await using var host = await SyncHost.StartAsync(connectionString, olx: true, afisha: true, _clock);

        await host.SyncedAsync();
        var first = host.Parts.Events.SyncEvents.Should().ContainSingle().Subject;

        first.Id.Should().Be(2102);
        first.Level.Should().Be(LogLevel.Information);
        first.Properties["PublisherInsertedCount"].Should().Be(2);
        first.Properties["SourceInsertedCount"].Should().Be(2);
        first.Properties["PublisherUpdatedCount"].Should().Be(0);
        first.Properties["SourceUpdatedCount"].Should().Be(0);
        first.Properties.Should().ContainKey("ElapsedMs");

        await host.SyncedAsync();

        host.Parts.Events.SyncEvents.Should().HaveCount(2);
        host.Parts.Events.SyncEvents[1].Properties["PublisherInsertedCount"].Should().Be(0);
    }

    [Fact]
    public async Task Sync_ShouldLogOneErrorEventWithTheStageKeyTypeAndCodes_AndNoErrorText_WhenARangeFails()
    {
        await using var connectionString = await SyncHost.CreateDatabaseAsync();
        await using var host = await SyncHost.StartAsync(connectionString, olx: true, afisha: true, _clock);
        await host.SyncedAsync();
        await ContentStoreProbe.ExecuteAsync(connectionString, "UPDATE scfd.content_sources SET url = 'https://moved.example/' WHERE key = @key", ("key", OlxConstants.SourceKey));
        var eventsBefore = host.Parts.Events.SyncEvents.Count;

        var error = (await host.SyncAsync()).ShouldFail();

        var logged = host.Parts.Events.SyncEvents.Skip(eventsBefore).Should().ContainSingle().Subject;
        logged.Id.Should().Be(2103);
        logged.Level.Should().Be(LogLevel.Error);
        logged.Properties["Phase"].Should().Be(ContentPackageSyncStageType.Sources);
        logged.Properties["ContentSourceKey"].Should().Be(OlxConstants.SourceKey);
        logged.Properties["ContentPublisherKey"].Should().Be(OlxConstants.OrganizationKey);
        logged.Properties["ErrorType"].Should().Be(AppErrorType.Conflict);
        logged.Properties["FailureCount"].Should().Be(1);
        logged.Properties["Failures"].Should().BeOfType<string>().Which.Should().MatchRegex("^\\d+:Write:Conflict:$");
        foreach (var failure in error.Failures)
            logged.Message.Should().NotContain(failure.Error.Message);
        logged.Message.Should().NotContain("moved.example").And.NotContain("declares a new");
        logged.Exception.Should().BeNull();
    }

    [Fact]
    public async Task Sync_ShouldLogExactlyOneCommitStageErrorWithNoRowValueAndNoSummary_WhenTwoRoutesCollideAtCommit()
    {
        await using var connectionString = await SyncHost.CreateDatabaseAsync();
        await using var host = await SyncHost.StartAsync(connectionString, olx: true, afisha: true, _clock);
        await host.SyncedAsync();
        // A stale row under another member name keeps the route the declared member re-inserts.
        await ContentStoreProbe.ExecuteAsync(connectionString,
            "UPDATE scfd.content_source_categories SET external_key = 'retired_member' WHERE id = (SELECT id FROM scfd.content_source_categories ORDER BY id LIMIT 1)");
        await ContentStoreProbe.ExecuteAsync(connectionString, "UPDATE scfd.content_publishers SET name = 'Old OLX name' WHERE key = @key", ("key", OlxConstants.OrganizationKey));
        await ContentStoreProbe.ExecuteAsync(connectionString, "UPDATE scfd.content_sources SET name = 'Old OLX source' WHERE key = @key", ("key", OlxConstants.SourceKey));
        var route = await ContentStoreProbe.ScalarAsync<string>(connectionString, "SELECT route FROM scfd.content_source_categories WHERE external_key = 'retired_member'");
        var eventsBefore = host.Parts.Events.Events.Count;

        var error = (await host.SyncAsync()).ShouldFail();

        error.StageType.Should().Be(ContentPackageSyncStageType.Commit);
        var logged = host.Parts.Events.Events.Skip(eventsBefore).Where(item => item.Id is 2102 or 2103 or 2104).ToArray();
        var failed = logged.Should().ContainSingle("the sync reports a failure once, and its summary or unknown outcome never").Subject;
        failed.Id.Should().Be(2103);
        failed.Level.Should().Be(LogLevel.Error);
        failed.Properties["Phase"].Should().Be(ContentPackageSyncStageType.Commit);
        failed.Properties["ErrorType"].Should().Be(AppErrorType.Conflict);
        failed.Properties["FailureCount"].Should().Be(1);
        failed.Properties["Failures"].Should().Be("-:Cause:Conflict:", "a deferred failure names no input and no field");
        failed.Properties["ContentSourceKey"].Should().BeNull("a deferred failure names no row");
        failed.Properties["ContentPublisherKey"].Should().BeNull();
        failed.Exception.Should().BeNull();
        var text = string.Join('\n', failed.Message, string.Join('\n', failed.Properties.Values.Select(value => value?.ToString())));
        text.Should().NotContain(route).And.NotContain("retired_member").And.NotContain("Old OLX").And.NotContain("ux_content_source_categories");
    }

    [Fact]
    public async Task Sync_ShouldKeepAnErrorMessageOutOfTheEvent_WhenFilesFailsWithAMarker()
    {
        await using var connectionString = await SyncHost.CreateDatabaseAsync();
        await using var host = await SyncHost.StartAsync(connectionString, olx: true, afisha: false, _clock);
        host.Parts.FileUploads.Failure = AppErrorFactory.ExternalUnavailable("planted-marker-7f3a");

        (await host.SyncAsync()).ShouldFail();

        var logged = host.Parts.Events.SyncEvents.Should().ContainSingle().Subject;
        logged.Properties["Phase"].Should().Be(ContentPackageSyncStageType.Logos);
        logged.Properties["ContentPublisherKey"].Should().Be(OlxConstants.OrganizationKey);
        logged.Message.Should().NotContain("planted-marker-7f3a");
        logged.Properties.Values.Select(value => value?.ToString()).Should().NotContain(value => value != null && value.Contains("planted-marker-7f3a"));
    }

    [Fact]
    public async Task Sync_ShouldLogOneErrorEventWithTheExceptionsTypeAndNoMessage_AndRethrow_WhenTheSyncThrows()
    {
        await using var connectionString = await SyncHost.CreateDatabaseAsync();
        await using var host = await SyncHost.StartAsync(connectionString, olx: true, afisha: false, _clock, configure: services =>
            services.AddSingleton<IContentPackageSyncHook>(new ThrowingHook()));

        var sync = () => host.SyncAsync();

        await sync.Should().ThrowAsync<InvalidOperationException>().WithMessage("planted-marker-7f3a");
        var logged = host.Parts.Events.Events.Where(item => item.Level >= LogLevel.Error).Should().ContainSingle().Subject;
        logged.Id.Should().Be(2105);
        logged.Properties["ExceptionType"].Should().Be(nameof(InvalidOperationException));
        logged.Message.Should().NotContain("planted-marker-7f3a");
        logged.Exception.Should().BeNull();
        (await ContentStoreProbe.AllRowsAsync(connectionString)).Should().BeEmpty();
        host.Eligible.Ids.Should().BeEmpty();
    }

    [Fact]
    public async Task Sync_ShouldLogTheCompositionCodes_WhenTheDeclarationsBreakARule()
    {
        await using var connectionString = await SyncHost.CreateDatabaseAsync();
        await using var host = await SyncHost.StartAsync(connectionString, olx: true, afisha: false, _clock, configure: services =>
            services.AddSingleton(OlxContentPackage.Declaration with { }));

        (await host.SyncAsync()).ShouldFail();

        var logged = host.Parts.Events.SyncEvents.Should().ContainSingle().Subject;
        logged.Properties["Phase"].Should().Be(ContentPackageSyncStageType.Composition);
        logged.Properties["Failures"]!.ToString().Should().StartWith("-:Cause:Validation:").And.Contain("DuplicatePublisherKey");
    }

    [Fact]
    public async Task Sync_ShouldLogAtMostTenFailures_AndTheTotalCount()
    {
        await using var connectionString = await SyncHost.CreateDatabaseAsync();
        await using var host = await SyncHost.StartAsync(connectionString, olx: false, afisha: false, _clock, configure: services =>
        {
            for (var index = 0; index < 12; index++)
                services.AddSingleton(PackageSamples.Package([PackageSamples.Publisher($"market_{index:D2}", string.Empty)], []));
        });

        var error = (await host.SyncAsync()).ShouldFail();

        error.Failures.Should().HaveCount(12);
        var logged = host.Parts.Events.SyncEvents.Should().ContainSingle().Subject;
        logged.Properties["Phase"].Should().Be(ContentPackageSyncStageType.Publishers);
        logged.Properties["FailureCount"].Should().Be(12);
        logged.Properties["Failures"]!.ToString()!.Split(';').Should().HaveCount(10);
        logged.Properties["ContentPublisherKey"].Should().Be("market_00");
    }

    [Theory]
    [InlineData("a logo the allow-list refuses", nameof(ContentPackageSyncStageType.Logos), "-:Cause:Validation:LogoRefused")]
    [InlineData("a publisher with a malformed key and no name", nameof(ContentPackageSyncStageType.Publishers),
        "0:Validation:Validation:RegularExpressionValidator+NotEmptyValidator")]
    [InlineData("another category set", nameof(ContentPackageSyncStageType.Categories),
        "0:Write:Validation:CategorySetChanged;1:Write:Validation:CategorySetChanged")]
    public async Task Sync_ShouldLogThePositionKindTypeAndCodesOfEachFailure(
        string breakage,
        string stage,
        string failures)
    {
        await using var connectionString = await SyncHost.CreateDatabaseAsync();
        if (breakage == "another category set")
        {
            await using var first = await SyncHost.StartAsync(connectionString, olx: false, afisha: false, _clock,
                configure: services => services.AddSingleton(Coded("coded_categories")));
            await first.SyncedAsync();
        }

        await using var host = await SyncHost.StartAsync(connectionString, olx: false, afisha: false, _clock,
            configure: services => services.AddSingleton(breakage switch
            {
                "a logo the allow-list refuses" => PackageSamples.Package(
                [
                    PackageSamples.Publisher("refused", "Refused") with
                    {
                        Logo = new FileContentSpec
                        {
                            ContentType = "image/svg+xml",
                            Content = Encoding.UTF8.GetBytes("<svg xmlns=\"http://www.w3.org/2000/svg\"><script/></svg>"),
                        },
                    },
                ], []),
                "another category set" => Coded("other_categories"),
                _ => PackageSamples.Package([PackageSamples.Publisher("Bad-Key", string.Empty)], []),
            }));

        (await host.SyncAsync()).ShouldFail();

        var logged = host.Parts.Events.SyncEvents.Should().ContainSingle().Subject;
        logged.Id.Should().Be(2103);
        logged.Properties["Phase"]!.ToString().Should().Be(stage);
        logged.Properties["Failures"].Should().Be(failures);
    }

    private static ContentPackageDeclaration Coded(string categorySetKey)
    {
        return PackageSamples.Package(
            [PackageSamples.Publisher("coded", "Coded")],
            [PackageSamples.Source("coded_site", "coded")],
            [ContentSourceCategoryBinding.Of<ContentPackageSyncTests.RoutedCategoryType>(new("coded_site"), categorySetKey)]);
    }

    /// <summary>Throws after every write, as a broken hook does.</summary>
    private sealed class ThrowingHook : IContentPackageSyncHook
    {
        public Task<Result> OnAppliedAsync(ContentPackageSyncSummary summary, CancellationToken cancellationToken = default)
        {
            throw new InvalidOperationException("planted-marker-7f3a");
        }
    }
}
