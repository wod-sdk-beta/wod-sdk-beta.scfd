using System.Net.Http.Headers;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using AwesomeAssertions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Npgsql;
using Scfd.Tests.Shared;
using WoD.Sdk.Beta.Be.Ai.Providers;
using WoD.Sdk.Beta.Be.Ai.Testing.Providers;
using WoD.Sdk.Beta.Be.Eca.ContentPackages.Models;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Enums;
using WoD.Sdk.Beta.Be.Identity.ApiKeys;
using WoD.Sdk.Beta.Be.Scfd.Delivery;
using WoD.Sdk.Beta.Be.Scfd.Module.PostExtraction;
using WoD.Sdk.Beta.Be.Scfd.Module.Readers;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.Scfd.Steps;

namespace Scfd.Tests.E2E.Contract;

/// <summary>Pins the shape of each answer the console reads to a recorded page its own tests decode.</summary>
/// <remarks><c>SCFD_WRITE_CONTRACT=1</c> records the pages again.</remarks>
public sealed partial class ConsoleContractPagesTests
{
    private const string WriteSwitch = "SCFD_WRITE_CONTRACT";
    private static readonly DateTimeOffset Start = new(2026, 11, 10, 9, 0, 0, TimeSpan.Zero);
    private static readonly JsonSerializerOptions Page = new() { WriteIndented = true, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    [Fact]
    public async Task Pages_ShouldKeepTheRecordedShape()
    {
        await using var connectionString = await ScfdTestDatabase.CreateMigratedAsync("console-pages");
        var caller = new ScriptedAiModelCaller();
        var catalog = new ConsoleFixtureCatalog();
        await using var host = ScfdApiFixture.CreateHost(connectionString, new Dictionary<string, string?>
        {
            ["Scfd:Processing:Ai:Enabled"] = "true",
            ["Ai:Module:RetriesPerModel"] = "0",
            [$"{PostExtractionConstants.SectionName}:Wanted:0:SubjectType"] = "event",
            [$"{PostExtractionConstants.SectionName}:Wanted:0:Domain"] = "style-fashion",
        }, services =>
        {
            services.AddSingleton<IAiModelCaller>(caller);
            // The registered content packages and catalogs name real sites; the pages record made-up ones only.
            services.RemoveAll<ContentPackageDeclaration>();
            services.RemoveAll<PipelinePlanDeclaration>();
            services.RemoveAll<SourceReaderBinding>();
            services.RemoveAll<IContentSourceCatalog>();
            services.AddSingleton<IContentSourceCatalog>(catalog);
            services.AddSharedReader(new ConsoleFixtureAdapter()).BindGenericReaders(ContentSourceReadMethod.Sitemap);
            services.AddSingleton<IDeliveryPostFilter, ConsoleFixtureFilter>();
            services.AddKeyedSingleton<ICaptureProcessor, ConsoleFixtureProcessor>(ConsoleFixtureProcessor.ProcessorKey);
        }, Start);
        using var client = host.CreateClient();
        client.DefaultRequestHeaders.Add(ApiKeyAuthenticationDefaults.HeaderName, ScfdApiFixture.OperatorKey);
        client.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        await using var database = NpgsqlDataSource.Create(connectionString);

        var seeded = await new ConsoleContractSeed(host, client, database, caller).RunAsync(catalog);
        var pages = new SortedDictionary<string, JsonObject>(StringComparer.Ordinal);
        var feeds = new Dictionary<string, long>
        {
            ["pull"] = await CountAsync(database, $"SELECT count(*) FROM scfd.subscription_event WHERE subscription_id='{seeded.Channel}'"),
            ["subjects.events"] = await CountAsync(database, "SELECT count(*) FROM scfd.subject_events"),
        };
        // The channel's subscriber reads one event of several, so its row says when it read and what still waits.
        await using (var scope = host.Services.CreateAsyncScope())
            await scope.ServiceProvider.GetRequiredService<IDeliveryBroker>().PullUntilAsync(seeded.Channel, page => page.HasMore, null, 1);
        foreach (var (name, path, body) in Reads(seeded))
            pages.Add(name, await ReadAsync(client, path, body, feeds.GetValueOrDefault(name)));

        if (Environment.GetEnvironmentVariable(WriteSwitch) == "1")
            Record(pages);
        else
            Drift(pages).Should().BeEmpty($"the console decodes the recorded pages; a meant change records them with {WriteSwitch}=1");
    }

    /// <summary>Lists each read of the console's kit under the client method that makes it.</summary>
    private static IEnumerable<(string Name, string Path, object? Body)> Reads(ConsoleSeeded seeded)
    {
        return
        [
            ("listTenants", "/api/tenants", null),
            ("listContentSources", "/api/content-sources", null),
            ("listPipelines", "/api/pipelines", null),
            ("listContentSourceOverview", "/api/content-sources/overview", null),
            ("listContentSourceCatalog", "/api/content-sources/catalog", null),
            ("listContentPublishers", "/api/content-publishers", null),
            ("getContentSourceImagePolicy", "/api/settings/content-source-images", null),
            ("getContentSourceCapabilities", $"/api/content-sources/{seeded.Listings}/capabilities", null),
            ("getContentSourceSummary", $"/api/content-sources/{seeded.Events}/summary", null),
            ("listContentSourceRuns", $"/api/content-sources/{seeded.Events}/runs?pageSize=3", null),
            ("listRuns", $"/api/runs?pipelineId={seeded.FollowUp}", null),
            ("pipelineStages.run", $"/api/runs/{seeded.FailedRun}", null),
            ("pipelineStages.audit", $"/api/runs/{seeded.FailedRun}/audit?offset=0&limit=50", null),
            ("pipelineStages.runSteps", $"/api/runs/{seeded.FailedRun}/steps", null),
            ("pipelineStages.list", $"/api/pipelines/{seeded.FollowUp}/stages", null),
            ("pipelineStages.list.preview", $"/api/pipelines/{seeded.Preview}/stages", null),
            ("pipelineStages.discoveries", $"/api/pipelines/{seeded.Preview}/discoveries?limit=50", null),
            ("listHosts", "/api/hosts", null),
            ("listPosts", "/api/posts", null),
            ("getPost", $"/api/posts/{seeded.Post}", null),
            ("getPost.merged", $"/api/posts/{seeded.MergedPost}", null),
            ("listPostRevisions", $"/api/posts/{seeded.Post}/revisions", null),
            ("listPostProcessing", $"/api/posts/{seeded.Post}/processing?limit=50", null),
            ("listContentSourcePosts", $"/api/content-sources/{seeded.Events}/posts?limit=200", null),
            ("listContentSourcePosts.listing", $"/api/content-sources/{seeded.Listings}/posts?limit=200", null),
            ("queryContentSourcePosts", $"/api/content-sources/{seeded.Events}/posts/query", new { limit = 2 }),
            ("queryContentSourcePosts.post", $"/api/content-sources/{seeded.Events}/posts/query", new { postId = seeded.Post }),
            (
                "queryContentSourcePosts.listing",
                $"/api/content-sources/{seeded.Listings}/posts/query",
                new { limit = 10 }),
            (
                "queryContentSourceProcessed",
                $"/api/content-sources/{seeded.Events}/processed/query",
                new { limit = 10 }),
            ("queryContentSourceProcessed.listing", $"/api/content-sources/{seeded.Listings}/processed/query", new { limit = 10 }),
            ("getContentSourceProcessedPost", $"/api/content-sources/{seeded.Events}/processed/{seeded.Post}", null),
            ("getContentSourceProcessedPost.listing", $"/api/content-sources/{seeded.Listings}/processed/{seeded.ListingPost}", null),
            ("getContentSourceProcessedPost.failed", $"/api/content-sources/{seeded.Events}/processed/{seeded.FailedPost}", null),
            ("listSubscriptions", "/api/subscriptions", null),
            ("pull", $"/api/subscriptions/{seeded.Channel}/events", null),
            ("subjects.search", "/api/subjects?q=craft", null),
            ("subjects.get", $"/api/subjects/{seeded.MergedSubject}", null),
            ("subjects.get.gone", $"/api/subjects/{seeded.GoneSubject}", null),
            ("subjects.posts", $"/api/subjects/{seeded.Subject}/posts", null),
            ("subjects.calendar", "/api/subjects/calendar?from=2026-12-01&to=2027-11-30", null),
            ("subjects.events", "/api/subjects/events", null),
        ];
    }

    private static async Task<long> CountAsync(NpgsqlDataSource database, string sql)
    {
        await using var command = database.CreateCommand(sql);
        return (long)(await command.ExecuteScalarAsync())!;
    }

    private static async Task<JsonObject> ReadAsync(
        HttpClient client,
        string path,
        object? body,
        long feedRows)
    {
        for (var attempt = 0; ; attempt++)
        {
            using var response = body is null
                ? await client.GetAsync(path)
                : await client.PostAsync(path, new StringContent(JsonSerializer.Serialize(body), Encoding.UTF8, "application/json"));
            var content = await response.Content.ReadAsStringAsync();
            response.IsSuccessStatusCode.Should().BeTrue($"{path} answered {(int)response.StatusCode}: {content}");
            var served = JsonNode.Parse(content)!;

            // A feed row is readable once no older transaction runs on the shared server, so it may lag its write.
            if (feedRows > 0 && served["data"]!["data"]!.AsArray().Count < feedRows)
            {
                attempt.Should().BeLessThan(600, $"{path} answers its {feedRows} rows within a minute: {content}");
                await Task.Delay(100);
                continue;
            }

            var stable = new Stable();
            return new JsonObject
            {
                ["request"] = $"{(body is null ? "GET" : "POST")} {stable.Text(path.Split('?')[0])}",
                ["response"] = stable.Of(served, null),
            };
        }
    }

    private static void Record(IReadOnlyDictionary<string, JsonObject> pages)
    {
        var folder = Folder();
        Directory.CreateDirectory(folder);
        foreach (var stale in Directory.EnumerateFiles(folder, "*.json"))
            File.Delete(stale);
        foreach (var (name, page) in pages)
            File.WriteAllText(Path.Combine(folder, $"{name}.json"), page.ToJsonString(Page) + "\n");
    }

    /// <summary>Lists how served pages differ from recorded ones: routes, keys, JSON kinds and capture flags.</summary>
    private static List<string> Drift(IReadOnlyDictionary<string, JsonObject> pages)
    {
        var folder = Folder();
        var recorded = Directory.EnumerateFiles(folder, "*.json")
            .ToDictionary(file => Path.GetFileNameWithoutExtension(file), file => JsonNode.Parse(File.ReadAllText(file))!.AsObject());
        var drift = new List<string>();
        drift.AddRange(recorded.Keys.Except(pages.Keys).Select(name => $"{name}: recorded, but no read serves it"));

        foreach (var (name, page) in pages)
        {
            if (!recorded.TryGetValue(name, out var was))
            {
                drift.Add($"{name}: no recorded page");
                continue;
            }

            var served = Shape(page["response"], "$").ToHashSet(StringComparer.Ordinal);
            var known = Shape(was["response"], "$").ToHashSet(StringComparer.Ordinal);
            drift.AddRange(served.Except(known).Select(line => $"{name}: the API now serves {line}"));
            drift.AddRange(known.Except(served).Select(line => $"{name}: the API no longer serves {line}"));
            if ((string?)page["request"] != (string?)was["request"])
                drift.Add($"{name}: read by {page["request"]}, recorded from {was["request"]}");
        }

        // The server writes capture flags as text that no enum declares, so their values are compared too.
        var flags = CaptureFlags(pages.Values);
        var recordedFlags = CaptureFlags(recorded.Values);
        if (!flags.SetEquals(recordedFlags))
            drift.Add($"captureFlags: served {string.Join(", ", flags)}; recorded {string.Join(", ", recordedFlags)}");

        return drift;
    }

    private static IEnumerable<string> Shape(JsonNode? node, string path)
    {
        return node switch
        {
            JsonObject value => value.SelectMany(property => Shape(property.Value, $"{path}.{Stable.Key(property.Key)}")).Prepend($"{path}:object"),
            JsonArray items => items.SelectMany(item => Shape(item, path + "[]")).Prepend($"{path}:array"),
            null => [$"{path}:null"],
            _ => [$"{path}:{(node.GetValueKind() is JsonValueKind.True or JsonValueKind.False ? "boolean" : node.GetValueKind().ToString().ToLowerInvariant())}"],
        };
    }

    private static SortedSet<string> CaptureFlags(IEnumerable<JsonNode?> nodes)
    {
        return new(nodes.SelectMany(node => node switch
        {
            JsonObject value => value.SelectMany(property => property.Key == "captureFlags"
                ? property.Value!.AsArray().Select(flag => flag!.GetValue<string>())
                : CaptureFlags([property.Value])),
            JsonArray items => CaptureFlags(items),
            _ => [],
        }), StringComparer.Ordinal);
    }

    private static string Folder()
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
        {
            if (File.Exists(Path.Combine(directory.FullName, "Scfd.BackendServices.slnx")))
                return Path.GetFullPath(Path.Combine(directory.FullName, "../scfd.frontend-services/packages/fe-scfd/tests/fixtures/api"));
        }

        throw new DirectoryNotFoundException("No Scfd.BackendServices.slnx above the test output.");
    }

    /// <summary>Makes ids, times, counts and cursors the same on every run, ids numbered as they first appear.</summary>
    private sealed partial class Stable
    {
        private readonly Dictionary<string, string> _ids = new(StringComparer.OrdinalIgnoreCase);

        public static string Key(string name)
        {
            return Guid.TryParse(name, out _) ? "{id}" : name;
        }

        public JsonNode? Of(JsonNode? node, string? key)
        {
            return node switch
            {
                JsonObject value => new JsonObject(value.Select(property =>
                    KeyValuePair.Create(Text(property.Key), Of(property.Value, property.Key)))),
                JsonArray items => new JsonArray([.. items.Select(item => Of(item, key))]),
                JsonValue value when value.GetValueKind() == JsonValueKind.Number => 1,
                JsonValue value when value.GetValueKind() == JsonValueKind.String =>
                    key is "next" or "nextCursor" or "nextPageToken" ? "cursor" : Text(value.GetValue<string>()),
                _ => node?.DeepClone(),
            };
        }

        public string Text(string value)
        {
            value = Id().Replace(value, match =>
            {
                if (!_ids.TryGetValue(match.Value, out var stable))
                    _ids[match.Value] = stable = $"00000000-0000-7000-8000-{_ids.Count + 1:D12}";
                return stable;
            });
            value = Time().Replace(value, "2026-01-01T00:00:00+00:00");
            value = Day().Replace(value, "2026-01-01");
            return Hash().Replace(value, new string('0', 64));
        }

        [GeneratedRegex("[0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12}")]
        private static partial Regex Id();

        [GeneratedRegex(@"\d{4}-\d{2}-\d{2}T\d{2}:\d{2}(:\d{2}(\.\d+)?)?(Z|[+-]\d{2}:\d{2})?")]
        private static partial Regex Time();

        [GeneratedRegex(@"^\d{4}-\d{2}-\d{2}$")]
        private static partial Regex Day();

        [GeneratedRegex("^[0-9a-f]{64}$")]
        private static partial Regex Hash();
    }
}
