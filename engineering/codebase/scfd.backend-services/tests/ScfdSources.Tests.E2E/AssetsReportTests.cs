using System.Net.Http.Json;
using System.Text.Json;
using AwesomeAssertions;
using Scfd.Api.Media;
using Microsoft.Extensions.DependencyInjection;
using WoD.Sdk.Beta.Be.Platforms.Enums;
using WoD.Sdk.Beta.Be.Scfd.Module.Media;
using WoD.Sdk.Beta.Be.Scfd.Steps;
using Scfd.Tests.Shared;
using static Scfd.Tests.Shared.ApiResponses;

namespace ScfdSources.Tests.E2E;

/// <summary>The copier records attempt outcomes and copy sizes; <c>assets report</c> reads only counts.</summary>
public sealed partial class ContentSourceAssetsTests
{
    private const string SellerPhone = "+998901234567";
    private const string SellerEmail = "seller@example.test";
    private const string SellerHandle = "@seller_example";

    [Fact]
    public async Task Copy_ShouldRecordCopiedTheBytesUploadedAndTheFinishTime_WhenItSucceeds()
    {
        await using var fixture = await Fixture.CreateAsync();
        var lane = await fixture.ContentSourceAsync("site", "web.example.test", "ownFetch");
        await fixture.CaptureAsync(lane, "https://web.example.test/post.png");
        await fixture.QueueAssetsAsync();

        (await RecordAsync(fixture, "kind='image'")).Should().Be("-|-|false|false", "a queued copy has no attempt on record");

        var asset = (await fixture.ClaimAssetAsync())!;
        fixture.Fetcher.Body = new byte[2345];
        await fixture.Worker().CopyAsync(asset, default);

        fixture.Files.Uploads.Should().ContainSingle();
        (await RecordAsync(fixture, "kind='image'")).Should().Be("copied|2345|true|true", "the bytes uploaded are the fetched body's length");
    }

    [Fact]
    public async Task Copy_ShouldRecordWhyItDidNotCopyAndKeepTheRetryWait_WhenAnAttemptFails()
    {
        await using var fixture = await Fixture.CreateAsync();
        var lane = await fixture.ContentSourceAsync("site", "web.example.test", "ownFetch");

        // outcome|bytes|copied|minutes until the next attempt
        (await AttemptAsync(fixture, await JobAsync(fixture, lane, "https://other.example.test/a.png"))).Should().Be("rejected|-|false|10080");
        (await AttemptAsync(fixture, await JobAsync(fixture, lane, "https://web.example.test/gone.png"), fetcher => fetcher.OutcomeType = FetchOutcomeType.Gone))
            .Should().Be("fetch_gone|-|false|1440");
        (await AttemptAsync(fixture, await JobAsync(fixture, lane, "https://web.example.test/robots.png"), fetcher => fetcher.OutcomeType = FetchOutcomeType.RobotsDisallowed))
            .Should().Be("fetch_robots_disallowed|-|false|1440");
        (await AttemptAsync(fixture, await JobAsync(fixture, lane, "https://web.example.test/limited.png"), fetcher => fetcher.OutcomeType = FetchOutcomeType.RateLimited))
            .Should().Be("fetch_rate_limited|-|false|60");
        (await AttemptAsync(fixture, await JobAsync(fixture, lane, "https://web.example.test/moved.png"), fetcher => fetcher.FinalUrl = new Uri("https://untrusted.example/image.png")))
            .Should().Be("redirected_off_policy|-|false|1440");
        (await AttemptAsync(fixture, await JobAsync(fixture, lane, "https://web.example.test/page.png"), fetcher => fetcher.ContentType = "text/html"))
            .Should().Be("unsupported_type|-|false|1440");
        (await AttemptAsync(fixture, await JobAsync(fixture, lane, "https://web.example.test/empty.png"), fetcher => fetcher.Body = []))
            .Should().Be("empty|-|false|1440");
        (await AttemptAsync(fixture, await JobAsync(fixture, lane, "https://web.example.test/big.png"), fetcher => fetcher.Body = new byte[5 * 1024 * 1024 + 1]))
            .Should().Be("too_large|-|false|1440");
        fixture.Files.Uploads.Should().BeEmpty("no refused attempt reached Files");

        var declined = await JobAsync(fixture, lane, "https://web.example.test/declined.png");

        (await AttemptAsync(fixture, declined, isDeclining: true)).Should().Be("files_declined|-|false|15", "the Files failure keeps its 15-minute retry");
        (await AttemptAsync(fixture, declined)).Should().Be($"copied|{FixtureFetcher.Png.Length}|true|0", "a later success replaces the failure on record");
        fixture.Files.Uploads.Should().ContainSingle();
    }

    [Fact]
    public async Task AssetsReport_ShouldCountCopiesAndLivePostsByContactAndPrintNoRowData()
    {
        await using var fixture = await Fixture.CreateAsync();
        var shop = await fixture.ContentSourceAsync("site", "shop.example.test", "ownFetch");
        var otherLane = shop with { ContentSource = await fixture.DeclareContentSourceAsync("site", "other.example.test", "ownFetch") };
        var quiet = await fixture.ContentSourceAsync("site", "quiet.example.test", "ownFetch");
        var empty = await fixture.ContentSourceAsync("site", "empty.example.test", "ownFetch");
        var unavailable = await fixture.ContentSourceAsync("site", "down.example.test", "ownFetch");
        // every value the report must not print: contacts, origin URLs, file ids (hyphenated or not), post URLs
        var leaks = new List<string> { SellerPhone, SellerPhone[1..], SellerEmail, SellerHandle, "https://", "instagram" };

        // shop: five live posts and the one it shares with other; a gone, a merged and a retired-link post are not live
        var first = await PostAsync(fixture, shop, ("phone", SellerPhone), ("email", SellerEmail));
        await PostAsync(fixture, shop, ("phone", SellerPhone));
        await PostAsync(fixture, shop, ("email", SellerEmail));
        await PostAsync(fixture, shop);
        await PostAsync(fixture, shop, ("handle", SellerHandle));
        var shared = await PostAsync(fixture, shop, ("phone", SellerPhone));
        var gone = await PostAsync(fixture, shop, ("phone", SellerPhone));
        var merged = await PostAsync(fixture, shop, ("phone", SellerPhone));
        var retired = await PostAsync(fixture, shop, ("phone", SellerPhone));
        await fixture.ExecuteAsync($"UPDATE scfd.posts SET status='gone' WHERE id='{gone}'");
        await fixture.ExecuteAsync($"UPDATE scfd.posts SET merged_into='{first}' WHERE id='{merged}'");
        await fixture.ExecuteAsync($"UPDATE scfd.post_links SET retired_at=now(),retired_reason='moved' WHERE post_id='{retired}'");
        await fixture.ExecuteAsync($"""
            INSERT INTO scfd.post_links(id,content_source_id,post_id,external_key,url,url_key,origin_key,role_type,state_since,first_seen_at,last_updated_at,check_capability)
            SELECT gen_random_uuid(),'{otherLane.ContentSource}',post_id,'second-link',url || '/second',url_key,origin_key,role_type,state_since,first_seen_at,last_updated_at,check_capability
            FROM scfd.post_links WHERE content_source_id='{shop.ContentSource}' AND post_id='{shared}'
            """);
        await PostAsync(fixture, otherLane, ("phone", SellerPhone));
        await PostAsync(fixture, otherLane);
        await PostAsync(fixture, quiet);

        (await fixture.ScalarAsync<int>($"SELECT jsonb_array_length(base->'contacts') FROM scfd.posts WHERE id='{first}'"))
            .Should().Be(2, "the report reads the contacts the resolved post carries");

        // shop: seven image jobs, four copied (one pre-release), two due (one failed, one untried), one deferred
        leaks.Add(await SeedCopyAsync(fixture, shop, "image", "https://shop.example.test/img/1.png", 1000, "copied"));
        leaks.Add(await SeedCopyAsync(fixture, shop, "image", "https://shop.example.test/img/2.png", 3000, "copied"));
        leaks.Add(await SeedCopyAsync(fixture, shop, "image", "https://shop.example.test/img/3.png", 2000, "copied"));
        leaks.Add(await SeedCopyAsync(fixture, shop, "image", "https://shop.example.test/img/4.png", null, null));
        await SeedQueuedAsync(fixture, shop, "image", "https://shop.example.test/img/5.png", "fetch_gone", TimeSpan.FromHours(-1));
        await SeedQueuedAsync(fixture, shop, "image", "https://shop.example.test/img/6.png", "too_large", TimeSpan.FromDays(1));
        await SeedQueuedAsync(fixture, shop, "image", "https://shop.example.test/img/7.png", null, TimeSpan.FromMinutes(-1));
        leaks.Add(await SeedCopyAsync(fixture, shop, "favicon", "https://shop.example.test/", 777, "copied"));
        leaks.Add(await SeedCopyAsync(fixture, otherLane, "image", "https://other.example.test/img/1.png", 500, "copied"));
        await SeedQueuedAsync(fixture, otherLane, "image", "https://other.example.test/img/2.png", "files_declined", TimeSpan.FromMinutes(-1));
        await SeedQueuedAsync(fixture, otherLane, "favicon", "https://other.example.test/", "fetch_gone", TimeSpan.FromMinutes(-1));
        leaks.Add(await SeedCopyAsync(fixture, unavailable, "image", "https://down.example.test/img/1.png", 100, "copied"));
        await fixture.ExecuteAsync($"UPDATE scfd.content_source_settings SET status='unavailable' WHERE content_source_id='{unavailable.ContentSource}'");
        leaks.AddRange((await fixture.ScalarAsync<string>("SELECT string_agg(origin_url, ',') FROM scfd.source_assets")).Split(','));
        leaks.AddRange((await fixture.ScalarAsync<string>("SELECT string_agg(url, ',') FROM scfd.post_links")).Split(','));
        leaks.AddRange((await fixture.ScalarAsync<string>("SELECT string_agg(file_id::text, ',') FROM scfd.source_assets")).Split(',').Select(id => id.Replace("-", "")));
        string before = await fixture.ScalarAsync<string>("SELECT md5(string_agg(a::text, '|' ORDER BY a.id)) FROM scfd.source_assets a");

        var report = await ReportAsync(fixture, "report");

        report.Exit.Should().Be(0, report.Error);
        report.Error.Should().BeEmpty();
        report.Output.TrimEnd().Split('\n').Should().ContainSingle("the report is one JSON line");
        foreach (string leak in leaks)
            report.Output.Should().NotContain(leak, "the report prints counts only");
        using var document = JsonDocument.Parse(report.Output);
        var root = document.RootElement;
        DateTimeOffset.Parse(root.GetProperty("generatedAt").GetString()!).Should().BeCloseTo(DateTimeOffset.UtcNow, TimeSpan.FromMinutes(5));
        root.GetProperty("contentSources").EnumerateArray().Select(source => source.GetProperty("key").GetString())
            .Should().Equal("other_example_test_source", "quiet_example_test_source", "shop_example_test_source");
        root.GetProperty("contentSources").EnumerateArray().Select(source => source.GetProperty("type").GetString()).Should().OnlyContain(type => type == "other");

        var shopReport = ContentSourceOf(root, shop.ContentSource);
        shopReport.GetProperty("key").GetString().Should().Be("shop_example_test_source");
        Same(shopReport.GetProperty("images"), """{"jobs":7,"copied":4,"due":2,"deferred":1,"byOutcome":{"copied":3,"fetch_gone":1,"too_large":1,"unrecorded":2}}""");
        Same(shopReport.GetProperty("bytes"), """{"sized":3,"unsized":1,"total":6000,"min":1000,"median":2000,"max":3000}""");
        Same(shopReport.GetProperty("favicon"), """{"isCopied":true}""");
        Same(shopReport.GetProperty("posts"), """{"total":6,"withContact":5,"withPhone":3,"withEmail":2}""");
        var otherReport = ContentSourceOf(root, otherLane.ContentSource);
        Same(otherReport.GetProperty("images"), """{"jobs":2,"copied":1,"due":1,"deferred":0,"byOutcome":{"copied":1,"files_declined":1}}""");
        Same(otherReport.GetProperty("bytes"), """{"sized":1,"unsized":0,"total":500,"min":500,"median":500,"max":500}""");
        Same(otherReport.GetProperty("favicon"), """{"isCopied":false}""");
        Same(otherReport.GetProperty("posts"), """{"total":3,"withContact":2,"withPhone":2,"withEmail":0}""");
        var quietReport = ContentSourceOf(root, quiet.ContentSource);
        Same(quietReport.GetProperty("images"), """{"jobs":0,"copied":0,"due":0,"deferred":0,"byOutcome":{}}""");
        Same(quietReport.GetProperty("bytes"), """{"sized":0,"unsized":0,"total":null,"min":null,"median":null,"max":null}""");
        Same(quietReport.GetProperty("favicon"), """{"isCopied":null}""");
        Same(quietReport.GetProperty("posts"), """{"total":1,"withContact":0,"withPhone":0,"withEmail":0}""");
        root.GetProperty("contentSources").EnumerateArray().Select(source => source.GetProperty("contentSourceId").GetString())
            .Should().NotContain(new[] { empty.ContentSource, unavailable.ContentSource }, "a source with no job and no post, and an unavailable one, are not listed");

        var totals = root.GetProperty("totals");
        totals.GetProperty("contentSources").GetInt32().Should().Be(3);
        Same(totals.GetProperty("images"), """{"jobs":9,"copied":5,"due":3,"deferred":1,"byOutcome":{"copied":4,"fetch_gone":1,"files_declined":1,"too_large":1,"unrecorded":2}}""");
        Same(totals.GetProperty("bytes"), """{"sized":4,"unsized":1,"total":6500,"min":500,"median":1000,"max":3000}""");
        Same(totals.GetProperty("posts"), """{"total":9,"withContact":6,"withPhone":4,"withEmail":2}""");

        var limited = await ReportAsync(fixture, "report", "--sources", $"{otherLane.ContentSource},{quiet.ContentSource},{Guid.NewGuid()}");

        limited.Exit.Should().Be(0, limited.Error);
        using var limitedDocument = JsonDocument.Parse(limited.Output);
        limitedDocument.RootElement.GetProperty("contentSources").EnumerateArray().Select(source => source.GetProperty("key").GetString())
            .Should().Equal("other_example_test_source", "quiet_example_test_source");
        Same(limitedDocument.RootElement.GetProperty("totals"), """
            {"contentSources":2,"images":{"jobs":2,"copied":1,"due":1,"deferred":0,"byOutcome":{"copied":1,"files_declined":1}},
             "bytes":{"sized":1,"unsized":0,"total":500,"min":500,"median":500,"max":500},
             "posts":{"total":4,"withContact":2,"withPhone":2,"withEmail":0}}
            """);
        (await fixture.ScalarAsync<string>("SELECT md5(string_agg(a::text, '|' ORDER BY a.id)) FROM scfd.source_assets a"))
            .Should().Be(before, "the report writes nothing");
    }

    [Fact]
    public async Task AssetsReport_ShouldRefuseNamingOnlyTheArgument_WhenTheSubCommandOrArgumentIsBad()
    {
        await using var fixture = await Fixture.CreateAsync();

        var none = await ReportAsync(fixture);
        var unknown = await ReportAsync(fixture, "rebuild");
        var badIds = await ReportAsync(fixture, "report", "--sources", "not-an-id");
        var badOption = await ReportAsync(fixture, "report", "--limit", "5");
        var stray = await ReportAsync(fixture, "report", "extra");

        foreach (var usage in new[] { none, unknown, stray })
        {
            usage.Exit.Should().Be(2);
            usage.Output.Should().BeEmpty();
            usage.Error.Should().Contain("Usage: assets report [--sources <id,id>]");
        }
        badIds.Exit.Should().Be(2);
        badIds.Error.Should().Contain("--sources").And.NotContain("not-an-id");
        badOption.Exit.Should().Be(2);
        badOption.Error.Should().Contain("--limit").And.NotContain("5");
        badIds.Output.Should().BeEmpty();
        badOption.Output.Should().BeEmpty();
    }

    /// <summary>Reads a job's record as <c>outcome|bytes|copied|finished</c>, a dash for an unrecorded value.</summary>
    private static Task<string> RecordAsync(Fixture fixture, string where)
    {
        return fixture.ScalarAsync<string>(
            $"SELECT concat_ws('|', COALESCE(outcome,'-'), COALESCE(bytes::text,'-'), (file_id IS NOT NULL)::text, (finished_at IS NOT NULL)::text) FROM scfd.source_assets WHERE {where}");
    }

    /// <summary>Queues one image job by hand, for an attempt the claim query would not hand out.</summary>
    private static async Task<ContentSourceAsset> JobAsync(
        Fixture fixture,
        Lane lane,
        string url)
    {
        Guid id = Guid.NewGuid();
        await fixture.ExecuteAsync($"INSERT INTO scfd.source_assets(id,content_source_id,kind,origin_url) VALUES('{id}','{lane.ContentSource}','image','{url}')");

        return new ContentSourceAsset(id, Guid.Parse(lane.ContentSource), false, url, "web.example.test", PlatformInstanceType.Other);
    }

    /// <summary>Runs one attempt against a fetch and a Files that the arguments configure.</summary>
    /// <returns>The job's record as <c>outcome|bytes|copied|minutes until the next attempt</c>.</returns>
    private static async Task<string> AttemptAsync(
        Fixture fixture,
        ContentSourceAsset asset,
        Action<FixtureFetcher>? configure = null,
        bool isDeclining = false)
    {
        fixture.Fetcher.OutcomeType = FetchOutcomeType.Ok;
        fixture.Fetcher.ContentType = "image/png";
        fixture.Fetcher.Body = FixtureFetcher.Png;
        fixture.Fetcher.FinalUrl = null;
        fixture.Files.IsDeclining = isDeclining;
        configure?.Invoke(fixture.Fetcher);
        await fixture.Worker().CopyAsync(asset, default);

        return await fixture.ScalarAsync<string>($"""
            SELECT concat_ws('|', outcome, COALESCE(bytes::text,'-'), (file_id IS NOT NULL)::text, abs(round(extract(epoch FROM retry_at-'{fixture.Now:O}')/60))::text)
            FROM scfd.source_assets WHERE id='{asset.Id}'
            """);
    }

    /// <summary>Seeds one job as a finished copy leaves it: a file, with the copier's bytes and outcome.</summary>
    /// <returns>The file id given to the copy, so the caller can check it is not printed.</returns>
    private static async Task<string> SeedCopyAsync(
        Fixture fixture,
        Lane lane,
        string kind,
        string url,
        long? bytes,
        string? outcome)
    {
        Guid file = Guid.NewGuid();
        string size = bytes?.ToString() ?? "NULL", recorded = outcome is null ? "NULL" : $"'{outcome}'", finished = outcome is null ? "NULL" : "now()";
        await fixture.ExecuteAsync($"""
            INSERT INTO scfd.source_assets(id,content_source_id,kind,origin_url,file_id,bytes,outcome,finished_at)
            VALUES(gen_random_uuid(),'{lane.ContentSource}','{kind}','{url}','{file}',{size},{recorded},{finished})
            """);

        return file.ToString("D");
    }

    /// <summary>Seeds one job that is not copied: its last outcome, if it was tried, and when it retries.</summary>
    private static async Task SeedQueuedAsync(
        Fixture fixture,
        Lane lane,
        string kind,
        string url,
        string? outcome,
        TimeSpan retryIn)
    {
        string recorded = outcome is null ? "NULL" : $"'{outcome}'", finished = outcome is null ? "NULL" : "now()";
        await fixture.ExecuteAsync($"""
            INSERT INTO scfd.source_assets(id,content_source_id,kind,origin_url,retry_at,outcome,finished_at)
            VALUES(gen_random_uuid(),'{lane.ContentSource}','{kind}','{url}',@retry,{recorded},{finished})
            """, ("retry", fixture.Now + retryIn));
    }

    /// <summary>Captures one post with the given contacts, as <c>(kind, value)</c> pairs, and returns its id.</summary>
    private static async Task<Guid> PostAsync(
        Fixture fixture,
        Lane lane,
        params (string Kind, string Value)[] contacts)
    {
        string url = "https://www.instagram.com/p/" + Guid.NewGuid().ToString("N") + "/";
        await DataAsync(await fixture.Client.PostAsJsonAsync("/api/posts/captures", new
        {
            contentSourceId = lane.ContentSource,
            capture = new { externalKey = url, url, requestUrl = url, finalUrl = url, httpStatus = 200, capturedAtUtc = DateTimeOffset.UtcNow,
                body = Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes(url)), contentProjection = url, contentType = "text/plain" },
            envelope = new { schema = "wod.post.v1", type = "other", title = url, text = url,
                contacts = contacts.Select(contact => new { type = contact.Kind, value = contact.Value, raw = contact.Value }).ToArray(),
                extraction = new { normVersion = "norm@1", rulesVersion = "rules@1" } },
        }));

        return Guid.Parse(await fixture.ScalarAsync<string>($"SELECT post_id::text FROM scfd.post_links WHERE content_source_id='{lane.ContentSource}' AND external_key='{url}'"));
    }

    private static Task<(int Exit, string Output, string Error)> ReportAsync(Fixture fixture, params string[] arguments)
    {
        return VerbOutput.CaptureAsync((output, error) => AssetsVerb.RunAsync(fixture.Host.Services, arguments, output, error, CancellationToken.None));
    }

    private static JsonElement ContentSourceOf(JsonElement root, string contentSourceId)
    {
        return root.GetProperty("contentSources").EnumerateArray().Single(source => source.GetProperty("contentSourceId").GetString() == contentSourceId);
    }

    private static void Same(JsonElement actual, string expected)
    {
        using var wanted = JsonDocument.Parse(expected);
        JsonElement.DeepEquals(actual, wanted.RootElement).Should().BeTrue($"expected {wanted.RootElement.GetRawText()} but read {actual.GetRawText()}");
    }
}
