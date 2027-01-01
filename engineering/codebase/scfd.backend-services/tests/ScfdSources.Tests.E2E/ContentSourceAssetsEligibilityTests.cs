using System.Net;
using AwesomeAssertions;
using Microsoft.Extensions.Logging.Testing;
using WoD.Sdk.Beta.Be.Scfd.Module.Media;

namespace ScfdSources.Tests.E2E;

/// <summary>The copier does no work for a source outside the host's eligible set.</summary>
public sealed partial class ContentSourceAssetsTests
{
    private const string AwayHost = "away.example.test";
    private const string HereHost = "here.example.test";

    [Fact]
    public async Task RunPassAsync_ShouldCopyOnlyEligibleJobs_WhenIneligibleOnesAreFirstAndResumeThemOnceEligible()
    {
        await using var fixture = await Fixture.CreateAsync();
        var (away, here) = await TwoSitesAsync(fixture);
        await fixture.QueueAssetsAsync();
        await MakeFirstAsync(fixture, away);
        fixture.Eligible.Publish([IdOf(here)]);
        string untouched = await JobsAsync(fixture, away);
        using var worker = fixture.Worker();

        await RunPassesAsync(worker, 4);

        (await CopiedKindsAsync(fixture, here)).Should().Be("favicon,image");
        (await JobsAsync(fixture, away)).Should().Be(untouched, "no claim, no retry time and no outcome");
        fixture.Fetcher.Requests.Should().NotBeEmpty().And.OnlyContain(request => request.Uri.Host == HereHost);

        fixture.Eligible.Publish([IdOf(away), IdOf(here)]);
        await RunPassesAsync(worker, 4);

        (await CopiedKindsAsync(fixture, away)).Should().Be("favicon,image");
    }

    [Fact]
    public async Task RunPassAsync_ShouldLogWithinTheAssetsIds_WhenFilesDeclinesACopy()
    {
        await using var fixture = await Fixture.CreateAsync();
        await TwoSitesAsync(fixture);
        await fixture.QueueAssetsAsync();
        fixture.Files.IsDeclining = true;
        var logger = new FakeLogger<ContentSourceAssetWorker>();
        using var worker = fixture.Worker(logger);

        await RunPassesAsync(worker, 1);

        var declined = logger.Collector.GetSnapshot().Should().ContainSingle(record => record.Id.Id == 1803).Which;
        var ids = declined.Scopes.OfType<IReadOnlyDictionary<string, object?>>().Should().ContainSingle().Which;
        $"{ids["AssetId"]}".Should().Be(declined.GetStructuredStateValue("AssetId"));
        ids.Should().ContainKey("ContentSourceId");
    }

    [Fact]
    public async Task QueueMissingAsync_ShouldQueueNoJob_WhenASourceIsNotEligible()
    {
        await using var fixture = await Fixture.CreateAsync();
        var (away, here) = await TwoSitesAsync(fixture);
        fixture.Eligible.Publish([IdOf(here)]);

        await fixture.QueueAssetsAsync();

        (await JobsAsync(fixture, away)).Should().BeEmpty();
        (await fixture.ScalarAsync<string>("SELECT string_agg(kind, ',' ORDER BY kind) FROM scfd.source_assets"))
            .Should().Be("favicon,image");
    }

    [Fact]
    public async Task RunPassAsync_ShouldDoNothingAndKeepTheScanDue_WhenNoSourceIsEligible()
    {
        await using var fixture = await Fixture.CreateAsync();
        var (_, here) = await TwoSitesAsync(fixture);
        fixture.Eligible.Publish([]);
        using var worker = fixture.Worker();

        (await worker.RunPassAsync(default)).Should().BeFalse();

        (await fixture.ScalarAsync<long>("SELECT count(*) FROM scfd.source_assets")).Should().Be(0);
        fixture.Fetcher.Requests.Should().BeEmpty();

        // The clock has not moved, so this pass queues only if the empty one left the scan due.
        fixture.Eligible.Publish([IdOf(here)]);

        (await worker.RunPassAsync(default)).Should().BeTrue();

        fixture.Eligible.Publish([]);
        string untouched = await JobsAsync(fixture, here);
        int requests = fixture.Fetcher.Requests.Count;

        (await worker.RunPassAsync(default)).Should().BeFalse();

        (await JobsAsync(fixture, here)).Should().Be(untouched);
        fixture.Fetcher.Requests.Should().HaveCount(requests);
    }

    [Fact]
    public async Task Read_ShouldServeACopiedAsset_WhenItsSourceIsNoLongerEligible()
    {
        await using var fixture = await Fixture.CreateAsync();
        var (away, here) = await TwoSitesAsync(fixture);
        await fixture.QueueAssetsAsync();
        await MakeFirstAsync(fixture, away);
        using var worker = fixture.Worker();
        await RunPassesAsync(worker, 1);
        var favicon = await fixture.ScalarAsync<Guid>("SELECT id FROM scfd.source_assets WHERE file_id IS NOT NULL");

        fixture.Eligible.Publish([IdOf(here)]);
        await RunPassesAsync(worker, 4);

        using var served = await fixture.Client.GetAsync($"/api/content-sources/{away.ContentSource}/assets/{favicon}");
        served.StatusCode.Should().Be(HttpStatusCode.OK);
        (await served.Content.ReadAsByteArrayAsync()).Should().Equal(FixtureFetcher.Png);
        (await CopiedKindsAsync(fixture, away)).Should().Be("favicon", "its image job is left alone and nothing is deleted");
    }

    [Fact]
    public async Task ClaimAsync_ShouldWorkOnTheEligibleSourcesOwnJob_WhenAPostAlsoLinksAnIneligibleSource()
    {
        await using var fixture = await Fixture.CreateAsync();
        var here = await fixture.ContentSourceAsync("instagram", "herepublisher", "official");
        await fixture.CaptureAsync(here, CdnImage);
        var away = here with { ContentSource = await fixture.DeclareContentSourceAsync("instagram", "awaypublisher", "official") };
        await fixture.ExecuteAsync("""
            INSERT INTO scfd.post_links(id,content_source_id,post_id,external_key,url,url_key,origin_key,role_type,state_since,first_seen_at,last_updated_at,check_capability)
            SELECT gen_random_uuid(),@away,post_id,'second-link',url || '/second',url_key,origin_key,role_type,state_since,first_seen_at,last_updated_at,check_capability
            FROM scfd.post_links WHERE content_source_id=@here
            """, ("away", IdOf(away)), ("here", IdOf(here)));
        fixture.Eligible.Publish([IdOf(here)]);

        await fixture.QueueAssetsAsync();

        (await fixture.ScalarAsync<Guid[]>("SELECT array_agg(content_source_id) FROM scfd.source_assets")).Should().Equal(IdOf(here));

        // The other source's job, as queued while it was eligible.
        fixture.Eligible.Publish([IdOf(here), IdOf(away)]);
        await fixture.QueueAssetsAsync();
        await MakeFirstAsync(fixture, away);
        fixture.Eligible.Publish([IdOf(here)]);

        (await fixture.ClaimAssetAsync())!.ContentSourceId.Should().Be(IdOf(here));
        (await fixture.ClaimAssetAsync()).Should().BeNull();
    }

    [Fact]
    public async Task ClaimAsync_ShouldNotJudgeTheImagesOfAnIneligibleSource_WhenTwentyOfThemAreOlder()
    {
        await using var fixture = await Fixture.CreateAsync();
        var away = await fixture.ContentSourceAsync("instagram", "awaypublisher", "official");
        var here = await fixture.ContentSourceAsync("instagram", "herepublisher", "official");
        await fixture.CaptureAsync(here, CdnImage);
        await fixture.QueueAssetsAsync();
        await fixture.QueueUnwantedAsync(away, 20);
        fixture.Eligible.Publish([IdOf(here)]);

        (await fixture.ClaimAssetAsync())!.Url.Should().Be(CdnImage);

        (await fixture.ScalarAsync<long>($"SELECT count(*) FROM scfd.source_assets WHERE retry_at<'{fixture.Now.AddHours(-23):O}'"))
            .Should().Be(20, "the other source's jobs keep their time");
    }

    [Theory]
    [InlineData("favicon")]
    [InlineData("image")]
    public async Task CopyAsync_ShouldSendNoRequestAndRecordNothing_WhenTheSourceStopsBeingEligibleAfterTheClaim(string kind)
    {
        await using var fixture = await Fixture.CreateAsync();
        var (_, here) = await TwoSitesAsync(fixture);
        fixture.Eligible.Publish([IdOf(here)]);
        await fixture.QueueAssetsAsync();
        await fixture.ExecuteAsync("UPDATE scfd.source_assets SET retry_at=@at WHERE kind<>@kind",
            ("at", fixture.Now.AddDays(1)), ("kind", kind));
        var asset = (await fixture.ClaimAssetAsync())!;
        string claimed = await JobsAsync(fixture, here);
        using var worker = fixture.Worker();

        fixture.Eligible.Publish([]);
        await worker.CopyAsync(asset, default);

        fixture.Fetcher.Requests.Should().BeEmpty();
        fixture.Files.Uploads.Should().BeEmpty();
        (await JobsAsync(fixture, here)).Should().Be(claimed, "the claim's lease stays and no attempt is on record");

        // The lease has run out and the source is back.
        await fixture.ExecuteAsync("UPDATE scfd.source_assets SET retry_at=@now WHERE id=@id", ("now", fixture.Now), ("id", asset.Id));
        fixture.Eligible.Publish([IdOf(here)]);
        var resumed = (await fixture.ClaimAssetAsync())!;
        await worker.CopyAsync(resumed, default);

        resumed.Id.Should().Be(asset.Id);
        (await CopiedKindsAsync(fixture, here)).Should().Be(kind);
    }

    [Fact]
    public async Task CopyAsync_ShouldRequestNoFurtherIcon_WhenTheSourceStopsBeingEligibleMidCopy()
    {
        await using var fixture = await Fixture.CreateAsync();
        var (_, here) = await TwoSitesAsync(fixture);
        fixture.Eligible.Publish([IdOf(here)]);
        await fixture.QueueAssetsAsync();
        var asset = (await fixture.ClaimAssetAsync())!;
        string claimed = await JobsAsync(fixture, here);
        fixture.Fetcher.OnRequest = () => fixture.Eligible.Publish([]);

        using var worker = fixture.Worker();
        await worker.CopyAsync(asset, default);

        asset.IsFavicon.Should().BeTrue();
        fixture.Fetcher.Requests.Should().ContainSingle("the home page was in flight; no icon is asked for after it");
        fixture.Files.Uploads.Should().BeEmpty();
        (await JobsAsync(fixture, here)).Should().Be(claimed);
    }

    /// <summary>Creates two sites, each with a pipeline for a favicon job and one post image on its own host.</summary>
    private static async Task<(Lane Away, Lane Here)> TwoSitesAsync(Fixture fixture)
    {
        async Task<Lane> SiteAsync(string host)
        {
            var lane = await fixture.ContentSourceAsync("site", host, "ownFetch");
            await fixture.CaptureAsync(lane, $"https://{host}/post.png");
            await fixture.ExecuteAsync("""
                INSERT INTO scfd.pipelines(id,content_source_id,scope_key,status,state_since,created_at)
                VALUES(gen_random_uuid(),@source,'eligibility','active',now(),now())
                """, ("source", IdOf(lane)));

            return lane;
        }

        return (await SiteAsync(AwayHost), await SiteAsync(HereHost));
    }

    private static Guid IdOf(Lane lane)
    {
        return Guid.Parse(lane.ContentSource);
    }

    /// <summary>Puts a source's jobs ahead of every other job of the same kind.</summary>
    private static Task MakeFirstAsync(Fixture fixture, Lane lane)
    {
        return fixture.ExecuteAsync(
            "UPDATE scfd.source_assets SET retry_at=@due WHERE content_source_id=@source",
            ("due", fixture.Now.AddDays(-1)), ("source", IdOf(lane)));
    }

    private static async Task RunPassesAsync(ContentSourceAssetWorker worker, int passes)
    {
        for (int pass = 0; pass < passes; pass++)
            await worker.RunPassAsync(default);
    }

    /// <summary>Reads everything a claim or an attempt writes on a source's jobs; empty when it has none.</summary>
    private static Task<string> JobsAsync(Fixture fixture, Lane lane)
    {
        return fixture.ScalarAsync<string>($"""
            SELECT COALESCE(string_agg(concat_ws('|', kind, retry_at::text, COALESCE(outcome,'-'), COALESCE(finished_at::text,'-'),
                COALESCE(file_id::text,'-')), ';' ORDER BY kind), '')
            FROM scfd.source_assets WHERE content_source_id='{lane.ContentSource}'
            """);
    }

    private static Task<string> CopiedKindsAsync(Fixture fixture, Lane lane)
    {
        return fixture.ScalarAsync<string>(
            $"SELECT COALESCE(string_agg(kind, ',' ORDER BY kind), '') FROM scfd.source_assets WHERE content_source_id='{lane.ContentSource}' AND file_id IS NOT NULL");
    }
}
