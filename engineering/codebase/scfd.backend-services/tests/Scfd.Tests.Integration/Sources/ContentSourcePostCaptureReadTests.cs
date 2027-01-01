using System.Text.Json;
using AwesomeAssertions;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Scfd.Tests.Shared;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Enums;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Module;
using WoD.Sdk.Beta.Be.Scfd.Module.Extraction;
using WoD.Sdk.Beta.Be.Scfd.Module.Sources;
using WoD.Sdk.Beta.Be.Scfd.Registration;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.Scfd.Testing.Registration;

namespace Scfd.Tests.Integration.Sources;

/// <summary>A source's post list reads the captures once for the page, not once for each of its posts.</summary>
public sealed class ContentSourcePostCaptureReadTests
{
    private const string Handle = "captures.example";

    [Fact]
    public async Task GetAllPosts_ShouldReadTheCapturesOnce_ForAWholePageOfPosts()
    {
        await using var host = await ContentSourceHost.StartAsync(new DateTimeOffset(2026, 11, 9, 8, 0, 0, TimeSpan.Zero));
        var id = (await host.Registry.Declarer().DeclareContentSourceAsync(new ContentSourceRegistration
        {
            Spec = ContentSourceSpecs.Web(Handle, ContentSourceReadMethod.Sitemap) with
            {
                ContentPublisherKey = await host.Registry.Declarer().PublisherKeyAsync(Handle),
            },
        })).ValueOrThrow().Id;
        foreach (var name in new[] { "one", "two", "three", "four", "five" })
        {
            host.Clock.Advance(TimeSpan.FromMinutes(1));
            (await host.Posts.SaveCaptureAsync(id, null, host.Capture(Handle, name, name),
                ContentSourceHost.Envelope(name, name))).ValueOrThrow();
        }

        var source = (await host.Registry.GetContentSourceAsync(id)).ValueOrThrow();
        await using var connection = await host.Services.GetRequiredKeyedService<NpgsqlDataSource>(ScfdModuleConstants.ServiceKey)
            .OpenConnectionAsync();
        var plans = new List<string>();
        connection.Notice += (_, message) => plans.Add(message.Notice.MessageText);
        // The server sends each statement's plan as it ran; without nested loops only a per-post search repeats a scan.
        await using (var explain = new NpgsqlCommand("""
            LOAD 'auto_explain';
            SET auto_explain.log_min_duration=0; SET auto_explain.log_analyze=on; SET auto_explain.log_format='json';
            SET client_min_messages=log; SET enable_nestloop=off
            """, connection))
            await explain.ExecuteNonQueryAsync();

        var posts = await PostgresContentSourceOverviewReadRepository.GetAllPostsAsync(connection, source, 50, new ListingFieldMaps([]), default);

        posts.Should().HaveCount(5);
        plans.SelectMany(CaptureScanLoops).Should().NotBeEmpty().And.OnlyContain(loops => loops <= 1);
    }

    /// <summary>Returns how often each scan of a captures partition ran in one logged plan.</summary>
    private static IReadOnlyList<double> CaptureScanLoops(string message)
    {
        using var plan = JsonDocument.Parse(message[message.IndexOf('{')..]);

        return [.. Nodes(plan.RootElement.GetProperty("Plan"))
            .Where(node => node.TryGetProperty("Relation Name", out var relation)
                && relation.GetString()!.StartsWith("captures", StringComparison.Ordinal))
            .Select(node => node.GetProperty("Actual Loops").GetDouble())];
    }

    private static IEnumerable<JsonElement> Nodes(JsonElement node)
    {
        return node.TryGetProperty("Plans", out var children) ? children.EnumerateArray().SelectMany(Nodes).Prepend(node) : [node];
    }
}
