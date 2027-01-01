using WoD.Sdk.Beta.Be.Files.Testing.Fakes;
using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using AwesomeAssertions;
using Scfd.Tests.Shared;
using Scfd.Api.Configurations;
using Scfd.Api.Media;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Logging.Testing;
using Microsoft.Extensions.Time.Testing;
using Npgsql;
using WoD.Sdk.Beta.Be.Eca.ContentPackages.Models;
using WoD.Sdk.Beta.Be.Files.Store;
using WoD.Sdk.Beta.Be.Files.Uploads;
using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Foundation.Time;
using WoD.Sdk.Beta.Be.Platforms.Enums;
using WoD.Sdk.Beta.Be.Scfd.Collection.Fetching;
using WoD.Sdk.Beta.Be.Scfd.Module.Media;
using WoD.Sdk.Beta.Be.Scfd.Module.Sources.Services;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.Scfd.Collection.Readers;
using WoD.Sdk.Beta.Be.Scfd.Registration;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.Scfd.Steps;
using WoD.Sdk.Beta.Be.Scfd.Testing.Registration;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Enums;
using WoD.Sdk.Beta.Be.Scfd.Module.Readers;
using WoD.Sdk.Beta.Be.ScfdAdapters.Instagram;
using static Scfd.Tests.Shared.ApiResponses;

namespace ScfdSources.Tests.E2E;

public sealed partial class ContentSourceAssetsTests
{
    private const string CdnImage = "https://scontent.example.cdninstagram.com/post.jpg?signature=fixture";
    private const string SecondImage = "https://scontent.example.fbcdn.net/post.jpg?signature=fixture";
    private static readonly string[] DefaultPresets = ["s1", "s2", "s3", "s4", "s5"];
    private const int FaviconLimit = 512 * 1024;

    [Fact]
    public async Task PackageStartup_ShouldKeepLogosPublicAndFaviconsPrivate_WhenSitesHavePipelines()
    {
        await using var fixture = await Fixture.CreateAsync(useStartupPackages: true);
        var publishers = fixture.Host.Services.GetServices<ContentPackageDeclaration>()
            .SelectMany(package => package.ContentPublishers).ToArray();
        publishers.Should().NotBeEmpty();
        var logoKeys = publishers.Select(publisher =>
        {
            var hash = Convert.ToHexStringLower(SHA256.HashData(publisher.Logo.Content.Span));
            return $"eca:content-publisher-logo:{publisher.Key.Value}:{hash}";
        });
        fixture.Files.LogoUploads.Select(upload => upload.IdempotencyKey).Should().BeEquivalentTo(logoKeys);
        fixture.Files.LogoUploads.Should().OnlyContain(upload => upload.Visibility == FileVisibility.Public);
        fixture.Files.Uploads.Should().BeEmpty();

        await using var scope = fixture.Host.Services.CreateAsyncScope();
        var registry = scope.ServiceProvider.GetRequiredService<IRegistrationBroker>();
        var sites = (await registry.GetAllContentSourcesAsync()).ValueOrThrow()
            .Where(source => source.PlatformInstanceType == PlatformInstanceType.Other
                && source.Status == ContentSourceStatus.Active && source.IsTurnedOn)
            .Select(source => source.Id);
        var pipelines = (await registry.GetAllPipelinesAsync()).ValueOrThrow();
        var expected = sites.Intersect(pipelines.Select(pipeline => pipeline.ContentSourceId)).ToArray();
        expected.Should().NotBeEmpty("the packages' plans give sites their pipelines at startup");

        await fixture.QueueAssetsAsync();
        await fixture.QueueAssetsAsync();
        (await fixture.ScalarAsync<long>("SELECT count(*) FROM scfd.source_assets")).Should().Be(expected.Length);

        using var worker = fixture.Worker();
        List<ContentSourceAsset> copies = [];
        while (await fixture.ClaimAssetAsync() is { } asset)
        {
            asset.IsFavicon.Should().BeTrue();
            copies.Add(asset);
            await worker.CopyAsync(asset, default);
        }

        copies.Select(asset => asset.ContentSourceId).Should().BeEquivalentTo(expected);
        fixture.Files.Uploads.Select(upload => upload.IdempotencyKey)
            .Should().BeEquivalentTo(copies.Select(asset => asset.Id.ToString("D")));
        fixture.Files.Uploads.Should().OnlyContain(upload =>
            upload.Visibility == FileVisibility.Private && upload.VariantPresets!.Count == 0);
        await fixture.QueueAssetsAsync();
        (await fixture.ClaimAssetAsync()).Should().BeNull();
    }

    [Fact]
    public async Task Copy_ShouldGoOnFromTheIconItsHostWasNotAskedFor_WhenTheFaviconIsClaimedAgain()
    {
        await using var fixture = await Fixture.CreateAsync(useStartupPackages: true);
        await fixture.QueueAssetsAsync();
        var asset = (await fixture.ClaimAssetAsync())!;
        asset.IsFavicon.Should().BeTrue();
        // A host paced beyond one fetch's wait: its icon is not asked for right after its home page.
        int icons = 0;
        fixture.Fetcher.Reply = request => request.Uri.AbsolutePath == "/favicon.ico" && icons++ == 0
            ? new FetchResponse { OutcomeType = FetchOutcomeType.FetchTimeout, RetryAfter = TimeSpan.FromSeconds(45), IsDeferred = true } : null;
        using var worker = fixture.Worker();

        await worker.CopyAsync(asset, default);
        await worker.CopyAsync(asset, default);

        fixture.Fetcher.Requests.Select(request => request.Uri.PathAndQuery)
            .Should().Equal([new Uri(asset.Url).PathAndQuery, "/favicon.ico", "/favicon.ico"],
                "a favicon that starts over at its home page takes the host's turn again and never reaches its icon");
        fixture.Files.Uploads.Should().ContainSingle(upload => upload.IdempotencyKey == asset.Id.ToString("D"));
    }

    [Fact]
    public async Task Copy_ShouldTakeTheFirstRasterIconThePageNames_WhenVectorsAndOtherHostsComeBeforeIt()
    {
        await using var fixture = await Fixture.CreateAsync();
        var asset = await fixture.FaviconAsync();
        fixture.Fetcher.Reply = request => request.Uri.AbsolutePath switch
        {
            "/" => Answer(request, "text/html; charset=utf-8", """
                <html><head>
                <link rel="stylesheet" href="/style.css">
                <link rel="icon" type="image/svg+xml" href="/typed-vector">
                <link rel="icon" href="/named-vector.svg">
                <link rel="icon" href="https://elsewhere.example.test/icon.png">
                <link rel="icon">
                <link rel="shortcut icon" href="icons/small.png">
                <link rel="apple-touch-icon" href="/touch.png">
                </head></html>
                """u8.ToArray()),
            _ => null,
        };
        using var worker = fixture.Worker();

        await worker.CopyAsync(asset, default);

        fixture.Fetcher.Requests.Select(request => request.Uri.AbsoluteUri).Should().Equal(asset.Url, asset.Url + "icons/small.png");
        fixture.Files.Uploads.Should().ContainSingle(upload => upload.IdempotencyKey == asset.Id.ToString("D") && upload.Name == "favicon.png");
    }

    [Theory]
    [InlineData("over the limit")]
    [InlineData("empty")]
    [InlineData("a vector the page does not tell")]
    public async Task Copy_ShouldTakeTheNextIcon_WhenTheFirstIs(string first)
    {
        await using var fixture = await Fixture.CreateAsync();
        var asset = await fixture.FaviconAsync();
        fixture.Fetcher.Reply = request => request.Uri.AbsolutePath switch
        {
            "/" => Answer(request, "text/html", """<link rel="icon" href="/first"><link rel="icon" href="/second">"""u8.ToArray()),
            "/first" when first == "over the limit" => Answer(request, "image/png", new byte[FaviconLimit + 1]),
            "/first" when first == "empty" => Answer(request, "image/png", []),
            "/first" => Answer(request, "image/svg+xml", "<svg/>"u8.ToArray()),
            _ => Answer(request, "image/png", new byte[FaviconLimit]),
        };
        using var worker = fixture.Worker();

        await worker.CopyAsync(asset, default);

        fixture.Fetcher.Requests.Select(request => request.Uri.AbsolutePath).Should().Equal("/", "/first", "/second");
        fixture.Files.Uploads.Should().ContainSingle(upload => upload.IdempotencyKey == asset.Id.ToString("D"));
        (await fixture.ScalarAsync<string>("SELECT outcome FROM scfd.source_assets WHERE kind='favicon'")).Should().Be("copied");
    }

    [Fact]
    public async Task Copy_ShouldRecordThatTheIconIsTooLarge_WhenNoOtherOneFits()
    {
        await using var fixture = await Fixture.CreateAsync();
        var asset = await fixture.FaviconAsync();
        fixture.Fetcher.Reply = request => request.Uri.AbsolutePath switch
        {
            "/" => Answer(request, "text/html", """<link rel="icon" href="/first">"""u8.ToArray()),
            "/first" => Answer(request, "image/png", new byte[FaviconLimit + 1]),
            _ => new FetchResponse { OutcomeType = FetchOutcomeType.Gone },
        };
        using var worker = fixture.Worker();

        await worker.CopyAsync(asset, default);

        fixture.Fetcher.Requests.Select(request => request.Uri.AbsolutePath).Should().Equal("/", "/first", "/favicon.ico");
        fixture.Files.Uploads.Should().BeEmpty();
        (await fixture.ScalarAsync<string>("SELECT outcome FROM scfd.source_assets WHERE kind='favicon'")).Should().Be("too_large");
    }

    [Fact]
    public async Task Claim_ShouldLeaveAnImageQueued_WhileTheHostItIsOnIsFurtherOffThanAFetchWaits()
    {
        await using var fixture = await Fixture.CreateAsync(new MediaAdapter("shop.example.test", new ContentSourceMediaHosts { Domains = ["cdn.example"] }));
        var lane = await fixture.ContentSourceAsync("site", "shop.example.test", "official");
        await fixture.CaptureAsync(lane, "https://img.cdn.example/one.jpg", "https://other.cdn.example/two.jpg");
        await fixture.QueueAssetsAsync();
        await fixture.ExecuteAsync("UPDATE scfd.source_assets SET retry_at=@at WHERE kind='favicon'", ("at", fixture.Now.AddDays(1)));

        async Task PaceAsync(string host, int seconds)
        {
            await fixture.ExecuteAsync("""
                INSERT INTO scfd.host_state(host_key,next_allowed_at,updated_at) VALUES(@host,@next,@now)
                ON CONFLICT (host_key) DO UPDATE SET next_allowed_at=excluded.next_allowed_at
                """, ("host", host), ("next", fixture.Now.AddSeconds(seconds)), ("now", fixture.Now));
        }

        await PaceAsync("shop.example.test", 3600);
        await PaceAsync("img.cdn.example", 45);

        var first = await fixture.ClaimAssetAsync();
        var none = await fixture.ClaimAssetAsync();
        await PaceAsync("img.cdn.example", 20);
        var second = await fixture.ClaimAssetAsync();

        first!.Url.Should().Be("https://other.cdn.example/two.jpg", "the pace of the source's own pages holds back no file on another host");
        none.Should().BeNull("the fetch would refuse a start this far off, once a gap");
        second!.Url.Should().Be("https://img.cdn.example/one.jpg", "the fetch can wait out the rest");
    }

    [Fact]
    public async Task Copy_ShouldStorePrivatelyAndServeThroughTheSource_WhenAnInstagramPostIsNew()
    {
        await using var fixture = await Fixture.CreateAsync();
        var lane = await fixture.ContentSourceAsync("instagram", "publisher", "official");
        await fixture.CaptureAsync(lane, CdnImage, SecondImage, "https://cdninstagram.com.evil.test/post.jpg");
        await fixture.QueueAssetsAsync();
        await fixture.QueueAssetsAsync();

        (await fixture.ScalarAsync<long>("SELECT count(*) FROM scfd.source_assets")).Should().Be(2);

        var worker = fixture.Worker();
        var asset = (await fixture.ClaimAssetAsync())!;

        asset.PlatformInstanceType.Should().Be(PlatformInstanceType.Instagram);
        asset.IsFavicon.Should().BeFalse();

        await worker.CopyAsync(asset, default);
        await worker.CopyAsync((await fixture.ClaimAssetAsync())!, default);

        (await fixture.ClaimAssetAsync()).Should().BeNull();
        fixture.Files.Uploads.Should().HaveCount(2).And.OnlyContain(upload => upload.Visibility == FileVisibility.Private);
        fixture.Files.Uploads.Should().OnlyContain(upload => upload.VariantPresets!.SequenceEqual(DefaultPresets));
        fixture.Files.Uploads.Select(upload => upload.IdempotencyKey).Should().OnlyHaveUniqueItems();
        var logo = fixture.Files.LogoUploads.Should().ContainSingle().Which;
        logo.Name.Should().Be("publisher.svg");
        logo.Visibility.Should().Be(FileVisibility.Public, "a publisher's logo is shown to anyone");
        fixture.Fetcher.Requests.Should().HaveCount(2).And.OnlyContain(request => !request.ShouldCacheResponse && request.Cookies == null && request.RobotsPolicyType == RobotsPolicyType.Ignore);
        foreach (var request in fixture.Fetcher.Requests)
        {
            request.DestinationPolicy!.IsAllowed(new Uri(SecondImage)).Should().BeTrue();
            request.DestinationPolicy.IsAllowed(new Uri("https://127.0.0.1/private")).Should().BeFalse();
            request.DestinationPolicy.IsAllowed(new Uri("https://untrusted.example/image.jpg")).Should().BeFalse();
        }

        JsonElement posts = await DataAsync(await fixture.Client.GetAsync($"/api/content-sources/{lane.ContentSource}/posts"));
        string[] images = posts.EnumerateArray().Single().GetProperty("imageUrls").EnumerateArray().Select(value => value.GetString()!).ToArray();
        images.Take(2).Should().OnlyContain(url => url.StartsWith($"/api/content-sources/{lane.ContentSource}/assets/", StringComparison.Ordinal));
        images[2].Should().Be("https://cdninstagram.com.evil.test/post.jpg");

        using var image = await fixture.Client.GetAsync(images[0]);

        image.StatusCode.Should().Be(HttpStatusCode.OK);
        (await image.Content.ReadAsByteArrayAsync()).Should().Equal(FixtureFetcher.Png);
        image.Content.Headers.ContentType!.MediaType.Should().Be("image/png");
        image.Headers.CacheControl!.Private.Should().BeTrue();

        using var preset = await fixture.Client.GetAsync(images[0] + "?preset=s3");

        preset.StatusCode.Should().Be(HttpStatusCode.OK);
        fixture.Files.RequestedPresets.Should().Equal("s3");

        using var unknown = await fixture.Client.GetAsync(images[0] + "?preset=wrong");

        unknown.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        using var unknownProblem = JsonDocument.Parse(await unknown.Content.ReadAsStringAsync());
        var unknownError = unknownProblem.RootElement.GetProperty("errors").EnumerateArray().Should().ContainSingle().Subject;
        unknownError.GetProperty("property").GetString().Should().Be("preset");
        unknownError.GetProperty("code").GetString().Should().Be("content_sources.image_preset_unknown");
        unknownError.GetProperty("message").GetString().Should().Be("Choose an image preset from s1 through s5.");
        using var anonymous = fixture.Host.GetTestClient();
        (await anonymous.GetAsync(images[0])).StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        using var narrow = await fixture.ReaderAsync(lane.Tenant, "pipelines:read");

        (await narrow.GetAsync(images[0])).StatusCode.Should().Be(HttpStatusCode.Forbidden);

        var other = await fixture.ContentSourceAsync("instagram", "otherpublisher", "official");
        using var foreign = await fixture.ReaderAsync(other.Tenant, "posts:read");

        (await foreign.GetAsync(images[0])).StatusCode.Should().Be(HttpStatusCode.OK, "one shared pool");
        (await fixture.Client.GetAsync(images[0].Replace(lane.ContentSource, other.ContentSource, StringComparison.Ordinal))).StatusCode.Should().Be(HttpStatusCode.NotFound);

        await fixture.QueueAssetsAsync();

        (await fixture.ClaimAssetAsync()).Should().BeNull();
    }

    [Fact]
    public async Task WorkerOptions_ShouldKeepTheDefaultWaitsAndDeadline()
    {
        await using var fixture = await Fixture.CreateAsync();

        var options = fixture.Host.Services.GetRequiredService<ContentSourceAssetWorkerOptions>();

        options.ScanInterval.Should().Be(TimeSpan.FromMinutes(1));
        options.IdleDelay.Should().Be(TimeSpan.FromSeconds(5));
        options.FailureDelay.Should().Be(TimeSpan.FromSeconds(15));
        options.CopyDeadline.Should().Be(TimeSpan.FromMinutes(2));
        options.RejectedWait.Should().Be(TimeSpan.FromDays(7));
        options.RefusedWait.Should().Be(TimeSpan.FromDays(1));
        options.FetchRetryWait.Should().Be(TimeSpan.FromHours(1));
        options.FilesDeclinedWait.Should().Be(TimeSpan.FromMinutes(15));
    }

    [Fact]
    public async Task ImageSettings_ShouldAllowTheOperatorOnlyAndApplyToNewPostsWithoutBackfill()
    {
        const string settings = "/api/settings/content-source-images";
        await using var fixture = await Fixture.CreateAsync();
        var lane = await fixture.ContentSourceAsync("instagram", "publisher", "official");
        var before = await DataAsync(await fixture.Client.GetAsync(settings));

        before.GetProperty("postPresets").EnumerateArray().Select(preset => preset.GetString()).Should().Equal(DefaultPresets);
        before.GetProperty("hasFilesConfigured").GetBoolean().Should().BeTrue();

        using var tenant = await fixture.ReaderAsync(lane.Tenant, "posts:read");
        using var forbidden = await tenant.PutAsJsonAsync(settings, new { postPresets = new[] { "s1" } });

        forbidden.StatusCode.Should().Be(HttpStatusCode.Forbidden);

        (await fixture.Client.FieldErrorsAsync(HttpMethod.Put, settings, new { postPresets = new[] { "s1", "wrong" } }))
            .Should().Equal(("postPresets[1]", "content_sources.image_preset_unknown", "Choose an image preset from s1 through s5."));
        (await fixture.Client.FieldErrorsAsync(HttpMethod.Put, settings, new { postPresets = new[] { "s1", "s2", "s3", "s4", "s5", "s1" } }))
            .Should().Equal(("postPresets", "MaximumCountValidator", "Send 5 items or fewer."));
        (await fixture.Client.FieldErrorsAsync(HttpMethod.Put, settings, new { }))
            .Should().Equal(("postPresets", "NotNullValidator", "'Post Presets' must not be empty."));
        (await fixture.Client.PutAsJsonAsync(settings, new { postPresets = new[] { "s1", "s1", "s2", "s3", "s4" } }))
            .StatusCode.Should().Be(HttpStatusCode.OK, "five presets fit, repeated or not");

        await fixture.CaptureAsync(lane, CdnImage);
        await fixture.ExecuteAsync("""
            UPDATE scfd.post_links SET first_seen_at = now() - interval '1 day' WHERE content_source_id = @source
            """, ("source", Guid.Parse(lane.ContentSource)));
        await fixture.CaptureAsync(lane, SecondImage);
        var saved = await DataAsync(await fixture.Client.PutAsJsonAsync(settings, new { postPresets = new[] { "s3", "s1" } }));

        saved.GetProperty("postPresets").EnumerateArray().Select(preset => preset.GetString()).Should().Equal("s1", "s3");

        await fixture.QueueAssetsAsync();
        var asset = (await fixture.ClaimAssetAsync())!;

        asset.Url.Should().Be(SecondImage);
        using var worker = fixture.Worker();
        await worker.CopyAsync(asset, default);

        fixture.Files.Uploads.Should().ContainSingle().Which.VariantPresets.Should().Equal("s1", "s3");
        (await fixture.ClaimAssetAsync()).Should().BeNull();
    }

    [Theory]
    [InlineData(15, 15)]
    [InlineData(20, 20)]
    [InlineData(21, 20)]
    public async Task Copy_ShouldTakeAtMost20CarouselImagesAndKeepRobotsForWebImages(int count, int expected)
    {
        await using var fixture = await Fixture.CreateAsync();
        var instagram = await fixture.ContentSourceAsync("instagram", "carousel", "official");
        var web = await fixture.ContentSourceAsync("site", "web.example.test", "ownFetch");
        string[] originals = Enumerable.Range(1, count).Select(index => $"https://scontent.example.cdninstagram.com/image-{index}.jpg?signature=fixture").ToArray();
        await fixture.CaptureAsync(instagram, originals);
        await fixture.CaptureAsync(web, "https://web.example.test/post.png");
        await fixture.QueueAssetsAsync();

        (await fixture.ScalarAsync<long>("SELECT count(*) FROM scfd.source_assets")).Should().Be(expected + 1);
        using var worker = fixture.Worker();
        while (await fixture.ClaimAssetAsync() is { } asset) await worker.CopyAsync(asset, default);
        fixture.Files.Uploads.Should().HaveCount(expected + 1);
        fixture.Fetcher.Requests.Where(request => request.Uri.Host.EndsWith(".cdninstagram.com", StringComparison.Ordinal))
            .Should().HaveCount(expected).And.OnlyContain(request => request.RobotsPolicyType == RobotsPolicyType.Ignore);
        fixture.Fetcher.Requests.Single(request => request.Uri.Host == "web.example.test").RobotsPolicyType.Should().Be(RobotsPolicyType.Obey);
        foreach (var request in fixture.Fetcher.Requests)
        {
            request.DestinationPolicy!.IsAllowed(new Uri("https://www.instagram.com/document")).Should().BeFalse();
            request.DestinationPolicy.IsAllowed(new Uri("https://scontent.example.cdninstagram.com.evil.test/image.jpg")).Should().BeFalse();
        }
        JsonElement posts = await DataAsync(await fixture.Client.GetAsync($"/api/content-sources/{instagram.ContentSource}/posts"));
        string[] images = posts.EnumerateArray().Single().GetProperty("imageUrls").EnumerateArray().Select(value => value.GetString()!).ToArray();
        images.Should().HaveCount(expected).And.OnlyContain(url => url.StartsWith($"/api/content-sources/{instagram.ContentSource}/assets/", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Queue_ShouldCopyAnImage_WhenVideosFillThePositionsBeforeIt()
    {
        await using var fixture = await Fixture.CreateAsync();
        var lane = await fixture.ContentSourceAsync("instagram", "publisher", "official");
        var videos = Enumerable.Range(1, PostMediaCopyConstants.MaxImagesPerPost)
            .Select(index => ("video", $"https://scontent.example.cdninstagram.com/clip-{index}.mp4"));
        await fixture.CaptureMediaAsync(lane, [.. videos, ("image", CdnImage)]);

        await fixture.QueueAssetsAsync();

        (await fixture.ScalarAsync<long>("SELECT count(*) FROM scfd.source_assets WHERE kind='image'"))
            .Should().Be(1, "the limit counts images, and the post holds one");
        (await fixture.ClaimAssetAsync()).Should().NotBeNull("the claim counts the same way as the queue");
    }

    [Fact]
    public async Task Copy_ShouldHoldOrDropAnInstagramImage_WhenHostSourceOrResponseRulesForbidIt()
    {
        await using var fixture = await Fixture.CreateAsync();
        var instagram = await fixture.ContentSourceAsync("instagram", "publisher", "official");
        var web = await fixture.ContentSourceAsync("site", "web.example.test", "ownFetch");
        var unofficial = await fixture.ContentSourceAsync("instagram", "unofficial", "ownFetch");
        await fixture.CaptureAsync(instagram, CdnImage);
        await fixture.CaptureAsync(web, SecondImage, "https://web.example.test/post.png");
        await fixture.CaptureAsync(unofficial, SecondImage);
        await fixture.QueueAssetsAsync();

        (await fixture.ScalarAsync<long>("SELECT count(*) FROM scfd.source_assets")).Should().Be(3);

        await fixture.ExecuteAsync("UPDATE scfd.content_source_settings SET status='unavailable' WHERE content_source_id=@source", ("source", Guid.Parse(web.ContentSource)));
        await fixture.ExecuteAsync("INSERT INTO scfd.host_state(host_key,paused_until) VALUES ('www.instagram.com',@until) ON CONFLICT(host_key) DO UPDATE SET paused_until=excluded.paused_until",
            ("until", fixture.Now.AddHours(1)));

        (await fixture.ClaimAssetAsync()).Should().BeNull();

        await fixture.ExecuteAsync("UPDATE scfd.host_state SET paused_until=NULL,retry_after_until=@until WHERE host_key='www.instagram.com'",
            ("until", fixture.Now.AddHours(1)));

        (await fixture.ClaimAssetAsync()).Should().BeNull();

        await fixture.ExecuteAsync("UPDATE scfd.host_state SET retry_after_until=NULL WHERE host_key='www.instagram.com'");
        await fixture.ExecuteAsync("UPDATE scfd.content_source_settings SET status='unavailable' WHERE content_source_id=@source OR content_source_id=@unofficial", ("source", Guid.Parse(instagram.ContentSource)), ("unofficial", Guid.Parse(unofficial.ContentSource)));

        (await fixture.ClaimAssetAsync()).Should().BeNull();

        await fixture.ExecuteAsync("UPDATE scfd.content_source_settings SET status='active' WHERE content_source_id=@source", ("source", Guid.Parse(instagram.ContentSource)));
        // A recapture can rotate the signed CDN URL without changing the post. Stop retrying its superseded URL.
        await fixture.ExecuteAsync("UPDATE scfd.posts SET base=jsonb_set(base,'{media}',jsonb_build_array(jsonb_build_object('type','image','url',@fresh))) ",
            ("fresh", SecondImage));

        (await fixture.ClaimAssetAsync()).Should().BeNull();

        await fixture.QueueAssetsAsync();
        var asset = (await fixture.ClaimAssetAsync())!;

        asset.Url.Should().Be(SecondImage);
        fixture.Fetcher.ContentType = "text/html";
        await fixture.Worker().CopyAsync(asset, default);

        fixture.Files.Uploads.Should().BeEmpty();
        var assets = fixture.Host.Services.GetRequiredService<IContentSourceAssetRepository>();
        (await assets.FindAsync(Guid.Parse(instagram.ContentSource), asset.Id, default)).Should().BeNull();
        fixture.Fetcher.ContentType = "image/png";
        fixture.Fetcher.Body = new byte[5 * 1024 * 1024 + 1];
        await fixture.Worker().CopyAsync(asset, default);

        fixture.Files.Uploads.Should().BeEmpty();
        fixture.Fetcher.Body = FixtureFetcher.Png;
        fixture.Fetcher.FinalUrl = new Uri("https://untrusted.example/image.png");
        await fixture.Worker().CopyAsync(asset, default);

        fixture.Files.Uploads.Should().BeEmpty();
    }

    [Fact]
    public async Task Claim_ShouldLeaveAnImageQueued_WhenEveryLinkOfItsPostIsAnOffSource()
    {
        await using var fixture = await Fixture.CreateAsync();
        var off = await fixture.ContentSourceAsync("instagram", "offpublisher", "official");
        var live = await fixture.ContentSourceAsync("instagram", "livepublisher", "official");
        await fixture.CaptureAsync(off, CdnImage);
        await fixture.CaptureAsync(live, SecondImage);
        await fixture.TurnOffAsync(off);
        await fixture.QueueAssetsAsync();

        (await fixture.ScalarAsync<long>("SELECT count(*) FROM scfd.source_assets")).Should().Be(2, "the copy is queued for the off source too");

        var worker = fixture.Worker();
        var asset = (await fixture.ClaimAssetAsync())!;

        asset.Url.Should().Be(SecondImage);

        await worker.CopyAsync(asset, default);

        (await fixture.ClaimAssetAsync()).Should().BeNull("the off source's copy stays unclaimed");
        fixture.Fetcher.Requests.Should().ContainSingle().Which.Uri.ToString().Should().Be(SecondImage, "nothing was fetched for the off source");
        (await fixture.ScalarAsync<long>("SELECT count(*) FROM scfd.source_assets WHERE file_id IS NULL")).Should().Be(1, "its row stays queued");

        await fixture.TurnOnAsync();
        await fixture.PassTheHourAsync();
        var resumed = (await fixture.ClaimAssetAsync())!;

        resumed.Url.Should().Be(CdnImage, "turning the source on resumes the queued copy as it was");

        await worker.CopyAsync(resumed, default);

        fixture.Files.Uploads.Should().HaveCount(2);
    }

    [Fact]
    public async Task Copy_ShouldResumeOnceWithTheSameId_WhenTheSourceIsTurnedBackOn()
    {
        await using var fixture = await Fixture.CreateAsync();
        var source = await fixture.ContentSourceAsync("instagram", "offpublisher", "official");
        await fixture.CaptureAsync(source, CdnImage);
        await fixture.QueueAssetsAsync();
        var queuedId = await fixture.ScalarAsync<Guid>("SELECT id FROM scfd.source_assets");

        await fixture.TurnOffAsync(source);

        (await fixture.ClaimAssetAsync()).Should().BeNull();
        fixture.Fetcher.Requests.Should().BeEmpty();
        fixture.Files.Uploads.Should().BeEmpty();

        await fixture.TurnOnAsync();
        await fixture.QueueAssetsAsync();

        (await fixture.ClaimAssetAsync()).Should().BeNull("a claim that found the copy unwanted put it off by an hour");

        await fixture.PassTheHourAsync();
        var resumed = (await fixture.ClaimAssetAsync())!;
        resumed.Id.Should().Be(queuedId);
        await fixture.Worker().CopyAsync(resumed, default);
        await fixture.QueueAssetsAsync();

        (await fixture.ClaimAssetAsync()).Should().BeNull();
        (await fixture.ScalarAsync<long>("SELECT count(*) FROM scfd.source_assets")).Should().Be(1);
        fixture.Fetcher.Requests.Should().ContainSingle().Which.Uri.ToString().Should().Be(CdnImage);
        fixture.Files.Uploads.Should().ContainSingle();
    }

    [Fact]
    public async Task Claim_ShouldTakeAnOffSourcesImage_WhenASourceThatIsOnAlsoLinksThePost()
    {
        await using var fixture = await Fixture.CreateAsync();
        var off = await fixture.ContentSourceAsync("instagram", "offpublisher", "official");
        await fixture.CaptureAsync(off, CdnImage);
        string other = await fixture.DeclareContentSourceAsync("instagram", "onpublisher", "official");
        await fixture.ExecuteAsync("""
            INSERT INTO scfd.post_links(id,content_source_id,post_id,external_key,url,url_key,origin_key,role_type,state_since,first_seen_at,last_updated_at,check_capability)
            SELECT gen_random_uuid(),@other,post_id,'second-link',url || '/second',url_key,origin_key,role_type,state_since,first_seen_at,last_updated_at,check_capability
            FROM scfd.post_links WHERE content_source_id=@off
            """, ("other", Guid.Parse(other)), ("off", Guid.Parse(off.ContentSource)));
        await fixture.TurnOffAsync(off);
        await fixture.QueueAssetsAsync();

        (await fixture.ScalarAsync<long>("SELECT count(*) FROM scfd.source_assets")).Should().Be(2);

        (await fixture.ClaimAssetAsync()).Should().NotBeNull("the post is not held by off sources alone");
        (await fixture.ClaimAssetAsync()).Should().NotBeNull("the off source's own copy of the same post fetches as well");
        (await fixture.ClaimAssetAsync()).Should().BeNull();
    }

    [Fact]
    public async Task Claim_ShouldTakeAnImage_WhenThePostItWasQueuedForDroppedItAndAnotherShowsIt()
    {
        await using var fixture = await Fixture.CreateAsync();
        var lane = await fixture.ContentSourceAsync("instagram", "publisher", "official");
        await fixture.CaptureAsync(lane, CdnImage);
        await fixture.QueueAssetsAsync();
        await fixture.CaptureAsync(lane, SecondImage, CdnImage);
        (await fixture.ScalarAsync<long>("SELECT count(*) FROM scfd.posts p JOIN scfd.source_assets a ON a.post_id=p.id"))
            .Should().Be(1, "the job names the post it was queued for");
        await fixture.ExecuteAsync("UPDATE scfd.posts SET base=jsonb_set(base,'{media}','[]') WHERE id=(SELECT post_id FROM scfd.source_assets)");

        (await fixture.ClaimAssetAsync())!.Url.Should().Be(CdnImage);

        await fixture.ExecuteAsync("UPDATE scfd.posts SET status='gone'");
        await fixture.PassTheHourAsync();
        (await fixture.ClaimAssetAsync()).Should().BeNull("no post wants it now");
    }

    [Fact]
    public async Task Claim_ShouldLeaveAnUnwantedImageItsTurn_WhenAWantedOneIsBeforeIt()
    {
        await using var fixture = await Fixture.CreateAsync();
        var lane = await fixture.ContentSourceAsync("instagram", "publisher", "official");
        await fixture.CaptureAsync(lane, CdnImage);
        await fixture.QueueAssetsAsync();
        await fixture.ExecuteAsync("UPDATE scfd.source_assets SET retry_at=@due", ("due", fixture.Now.AddDays(-2)));
        await fixture.QueueUnwantedAsync(lane, 3);

        (await fixture.ClaimAssetAsync())!.Url.Should().Be(CdnImage);

        (await fixture.ScalarAsync<long>("SELECT count(*) FROM scfd.source_assets WHERE retry_at<now()")).Should().Be(3);
        (await fixture.ClaimAssetAsync()).Should().BeNull();
        (await fixture.ScalarAsync<long>("SELECT count(*) FROM scfd.source_assets WHERE retry_at<now()")).Should().Be(0);
    }

    [Fact]
    public async Task Claim_ShouldGiveEachImageToOneHost_WhenHostsClaimAtOnce()
    {
        await using var fixture = await Fixture.CreateAsync();
        var lane = await fixture.ContentSourceAsync("instagram", "publisher", "official");
        string[][] posts = [.. Enumerable.Range(0, 160).Select(index => $"https://scontent.example.cdninstagram.com/{index}.jpg").Chunk(20)];
        foreach (string[] images in posts)
            await fixture.CaptureAsync(lane, images);
        await fixture.QueueAssetsAsync();

        // A claim holds the twenty jobs it may judge, so eight at once find work in 160.
        var claimed = await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => fixture.ClaimAssetAsync()));

        claimed.Should().NotContainNulls().And.OnlyHaveUniqueItems(asset => asset!.Id);
    }

    [Fact]
    public async Task Claim_ShouldReachAWantedImage_WhenMoreThanTwentyUnwantedOnesAreOlder()
    {
        await using var fixture = await Fixture.CreateAsync();
        var lane = await fixture.ContentSourceAsync("instagram", "publisher", "official");
        await fixture.CaptureAsync(lane, CdnImage);
        await fixture.QueueAssetsAsync();
        await fixture.QueueUnwantedAsync(lane, 45);

        ContentSourceAsset? asset = null;
        int claims = 0;
        while (asset is null && claims < 5)
        {
            asset = await fixture.ClaimAssetAsync();
            claims++;
        }

        asset!.Url.Should().Be(CdnImage);
        claims.Should().Be(3, "each claim puts twenty unwanted images behind it");
    }

    [Fact]
    public async Task Claim_ShouldJudgeAtMostTwentyImages_WhenManyWait()
    {
        await using var fixture = await Fixture.CreateAsync();
        var lane = await fixture.ContentSourceAsync("instagram", "publisher", "official");
        await fixture.QueueUnwantedAsync(lane, 45);

        (await fixture.ClaimAssetAsync()).Should().BeNull();

        (await fixture.ScalarAsync<long>("SELECT count(*) FROM scfd.source_assets WHERE retry_at>now()")).Should().Be(20);
        (await fixture.ScalarAsync<bool>("SELECT bool_and(outcome IS NULL AND finished_at IS NULL) FROM scfd.source_assets"))
            .Should().BeTrue("no attempt was made");
    }

    [Theory]
    [InlineData("https://scontent.example.cdninstagram.com/a.jpg", true)]
    [InlineData("https://scontent.example.fbcdn.net/a.jpg", true)]
    [InlineData("https://scontent.example.fbcdn.net:443/a.jpg", true)]
    [InlineData("http://scontent.example.fbcdn.net/a.jpg", false)]
    [InlineData("https://scontent.example.fbcdn.net:8443/a.jpg", false)]
    [InlineData("https://user:password@scontent.example.fbcdn.net/a.jpg", false)]
    [InlineData("https://scontent.example.fbcdn.net/a.jpg?access_token=fixture", false)]
    [InlineData("https://fbcdn.net/a.jpg", false)]
    [InlineData("https://fbcdn.net.evil.test/a.jpg", false)]
    [InlineData("https://127.0.0.1/a.jpg", false)]
    public void InstagramDestination_ShouldAllowOnlyCredentialFreeMetaCdnImages(string url, bool allowed)
    {
        new ContentSourceAssetDestination("publisher", InstagramMedia.SignedHosts.Suffixes).IsAllowed(new Uri(url)).Should().Be(allowed);
        new ContentSourceAssetDestination("web.example.test", []).IsAllowed(new Uri(url)).Should().BeFalse();
        new ContentSourceAssetDestination("web.example.test", []).IsAllowed(new Uri("https://web.example.test/image.jpg")).Should().BeTrue();
    }

    [Theory]
    [InlineData("https://www.olx.uz/a.jpg", true)]
    [InlineData("https://apollo.olxcdn.com/a.jpg", true)]
    [InlineData("https://APOLLO.OLXCDN.COM/a.jpg", true)]
    [InlineData("https://olxcdn.com/a.jpg", true)]
    [InlineData("https://a.b.olxcdn.com/a.jpg", true)]
    [InlineData("https://apollo.olxcdn.com:443/a.jpg", true)]
    [InlineData("https://olxcdn.com.evil.test/a.jpg", false)]
    [InlineData("https://apollo.olxcdn.com.evil.test/a.jpg", false)]
    [InlineData("https://evilolxcdn.com/a.jpg", false)]
    [InlineData("https://apollo.evilolxcdn.com/a.jpg", false)]
    [InlineData("https://olxcdn.co/a.jpg", false)]
    [InlineData("http://apollo.olxcdn.com/a.jpg", false)]
    [InlineData("https://apollo.olxcdn.com:8443/a.jpg", false)]
    [InlineData("https://user@apollo.olxcdn.com/a.jpg", false)]
    [InlineData("https://user:password@apollo.olxcdn.com/a.jpg", false)]
    [InlineData("https://127.0.0.1/a.jpg", false)]
    [InlineData("https://scontent.example.fbcdn.net/a.jpg", false)]
    public void WebDestination_ShouldAllowOnlyTheSourceHostAndDeclaredDomains(string url, bool allowed)
    {
        new ContentSourceAssetDestination("www.olx.uz", [], ["olxcdn.com"]).IsAllowed(new Uri(url)).Should().Be(allowed);
        // Undeclared sources allow their own host and nothing else.
        new ContentSourceAssetDestination("www.olx.uz", []).IsAllowed(new Uri(url)).Should().Be(new Uri(url).Host == "www.olx.uz");
        // Declared domains never widen the Instagram branch, which still allows Meta's media CDNs only.
        new ContentSourceAssetDestination("www.olx.uz", InstagramMedia.SignedHosts.Suffixes, ["olxcdn.com"]).IsAllowed(new Uri(url))
            .Should().Be(url == "https://scontent.example.fbcdn.net/a.jpg");
    }

    [Fact]
    public async Task Copy_ShouldTakeOnlyTheFirstImagesPrivatelyAtTheDeclaredPace_WhenADomainIsDeclared()
    {
        await using var fixture = await Fixture.CreateAsync(new MediaAdapter("shop.example.test", new ContentSourceMediaHosts { Domains = ["cdn.example"], Limit = 2 }));
        var lane = await fixture.ContentSourceAsync("site", "shop.example.test", "ownFetch");
        string[] original = ["https://img.cdn.example/1.jpg", "https://img.cdn.example/2.jpg", "https://img.cdn.example/3.jpg", "https://cdn.example.evil.test/4.jpg"];
        await fixture.CaptureAsync(lane, original);
        // Every image of these posts is inside the limit, so only its host, scheme, port or userinfo keeps it out.
        string[] rejected =
        [
            "https://cdn.example.evil.test/a.jpg", "https://evilcdn.example/b.jpg", "https://img.cdn.example:8443/c.jpg",
            "https://user@img.cdn.example/d.jpg", "http://img.cdn.example/e.jpg", "https://cdn.example.evil.test@img.cdn.example/f.jpg",
            "https://img.cdn.example\\@evil.test/g.jpg", "ftp://img.cdn.example/h.jpg",
        ];
        foreach (var pair in rejected.Chunk(2)) await fixture.CaptureAsync(lane, pair);
        await fixture.QueueAssetsAsync();
        await fixture.QueueAssetsAsync();

        (await fixture.ScalarAsync<long>("SELECT count(*) FROM scfd.source_assets")).Should().Be(2);
        (await fixture.ScalarAsync<long>("SELECT count(*) FROM scfd.source_assets WHERE origin_url IN ('https://img.cdn.example/1.jpg','https://img.cdn.example/2.jpg')"))
            .Should().Be(2);

        // A recapture that moves an image past the limit stops its claim; moving it back restores it.
        string Media(params string[] urls)
        {
            return JsonSerializer.Serialize(urls.Select(url => new { type = "image", url }));
        }

        const string Reorder = "UPDATE scfd.posts SET base=jsonb_set(base,'{media}',@media::jsonb) WHERE jsonb_array_length(base->'media')=4";
        await fixture.ExecuteAsync(Reorder, ("media", Media(original[1], original[2], original[3], original[0])));
        using var worker = fixture.Worker();
        var first = (await fixture.ClaimAssetAsync())!;

        first.ContentSourceId.Should().Be(Guid.Parse(lane.ContentSource));
        first.Url.Should().Be(original[1]);

        await worker.CopyAsync(first, default);

        (await fixture.ClaimAssetAsync()).Should().BeNull();

        await fixture.ExecuteAsync(Reorder, ("media", Media(original)));
        await fixture.PassTheHourAsync();
        while (await fixture.ClaimAssetAsync() is { } asset) await worker.CopyAsync(asset, default);

        fixture.Files.Uploads.Should().HaveCount(2).And.OnlyContain(upload => upload.Visibility == FileVisibility.Private);
        fixture.Files.Uploads.Select(upload => upload.IdempotencyKey).Should().OnlyHaveUniqueItems();
        fixture.Fetcher.Requests.Select(request => request.Uri.AbsoluteUri).Should().BeEquivalentTo(original[..2]);
        fixture.Fetcher.Requests.Should().OnlyContain(request => request.MinDelay == TimeSpan.FromSeconds(2)
            && request.RobotsPolicyType == RobotsPolicyType.Obey && !request.ShouldCacheResponse && request.Cookies == null);
        foreach (var request in fixture.Fetcher.Requests)
        {
            request.DestinationPolicy!.IsAllowed(new Uri("https://other.cdn.example/x.jpg")).Should().BeTrue();
            request.DestinationPolicy.IsAllowed(new Uri("https://shop.example.test/x.jpg")).Should().BeTrue();
            request.DestinationPolicy.IsAllowed(new Uri("https://cdn.example.evil.test/x.jpg")).Should().BeFalse();
            request.DestinationPolicy.IsAllowed(new Uri("https://evilcdn.example/x.jpg")).Should().BeFalse();
            request.DestinationPolicy.IsAllowed(new Uri("https://img.cdn.example:8443/x.jpg")).Should().BeFalse();
            request.DestinationPolicy.IsAllowed(new Uri("https://127.0.0.1/x.jpg")).Should().BeFalse();
        }

        JsonElement posts = await DataAsync(await fixture.Client.GetAsync($"/api/content-sources/{lane.ContentSource}/posts"));
        string[] images = posts.EnumerateArray().Single(post => post.GetProperty("imageUrls").GetArrayLength() == 4)
            .GetProperty("imageUrls").EnumerateArray().Select(value => value.GetString()!).ToArray();
        images.Take(2).Should().OnlyContain(url => url.StartsWith($"/api/content-sources/{lane.ContentSource}/assets/", StringComparison.Ordinal));
        images.Skip(2).Should().Equal(original[2], original[3]);

        using var image = await fixture.Client.GetAsync(images[0]);

        image.StatusCode.Should().Be(HttpStatusCode.OK);

        await fixture.QueueAssetsAsync();

        (await fixture.ClaimAssetAsync()).Should().BeNull();
    }

    [Fact]
    public async Task Queue_ShouldCoverTheApexSubdomainsAndSourceHost_WhenADomainIsDeclared()
    {
        await using var fixture = await Fixture.CreateAsync(new MediaAdapter("shop.example.test", new ContentSourceMediaHosts { Domains = ["cdn.example"] }));
        var lane = await fixture.ContentSourceAsync("site", "shop.example.test", "ownFetch");
        string[] queued = ["https://cdn.example/a.jpg", "https://IMG.CDN.EXAMPLE/b.jpg", "https://deep.img.cdn.example/c.jpg", "https://shop.example.test/own.jpg"];
        await fixture.CaptureAsync(lane, [.. queued, "https://cdn.example.evil.test/d.jpg", "https://notcdn.example/e.jpg"]);
        await fixture.QueueAssetsAsync();

        (await fixture.ScalarAsync<long>("SELECT count(*) FROM scfd.source_assets")).Should().Be(4);
        using var worker = fixture.Worker();
        while (await fixture.ClaimAssetAsync() is { } asset) await worker.CopyAsync(asset, default);
        fixture.Files.Uploads.Should().HaveCount(4);
        // The source's own host keeps the host's pacing; only the declared domain's images carry the declared gap.
        fixture.Fetcher.Requests.Where(request => request.Uri.Host == "shop.example.test").Should().ContainSingle().Which.MinDelay.Should().BeNull();
        fixture.Fetcher.Requests.Where(request => request.Uri.Host != "shop.example.test").Should().HaveCount(3)
            .And.OnlyContain(request => request.MinDelay == TimeSpan.FromSeconds(2) && request.RobotsPolicyType == RobotsPolicyType.Obey);
    }

    [Fact]
    public async Task Queue_ShouldTakeOnlyOwnHostImages_WhenASiteSourceDeclaresNoMedia()
    {
        await using var fixture = await Fixture.CreateAsync();
        var plain = await fixture.ContentSourceAsync("site", "plain.example.test", "ownFetch");
        await fixture.CaptureAsync(plain, "https://img.cdn.example/1.jpg", "https://plain.example.test/own.png", "https://olxcdn.com/2.jpg");
        await fixture.QueueAssetsAsync();

        (await fixture.ScalarAsync<long>("SELECT count(*) FROM scfd.source_assets")).Should().Be(1);

        var asset = (await fixture.ClaimAssetAsync())!;

        asset.Url.Should().Be("https://plain.example.test/own.png");

        await fixture.Worker().CopyAsync(asset, default);

        fixture.Fetcher.Requests.Should().ContainSingle().Which.MinDelay.Should().BeNull();
        fixture.Fetcher.Requests.Single().RobotsPolicyType.Should().Be(RobotsPolicyType.Obey);
        fixture.Fetcher.Requests.Single().DestinationPolicy!.IsAllowed(new Uri("https://img.cdn.example/1.jpg")).Should().BeFalse();
    }

    [Fact]
    public async Task MediaRules_ShouldFollowTheServingReaderAndBeCachedForOneMinute()
    {
        var declared = new ContentSourceMediaHosts { Domains = [".CDN.Example", "localhost", "not a host.example"], Limit = 3, MinDelay = TimeSpan.FromSeconds(5) };
        await using var fixture = await Fixture.CreateAsync(
            new MediaAdapter("twice.example.test", declared), new MediaAdapter("twice.example.test", declared),
            new MediaAdapter("shop.example.test", declared), new MediaAdapter("late.example.test", declared));
        var twice = await fixture.ContentSourceAsync("site", "twice.example.test", "ownFetch");
        var shop = await fixture.ContentSourceAsync("site", "shop.example.test", "ownFetch");
        var clock = fixture.Clock;
        var rules = new ContentSourceMediaRules(fixture.Host.Services.GetRequiredService<IServiceScopeFactory>(),
            fixture.Host.Services.GetRequiredService<SourceReaders>(), new UtcClock(clock));

        var found = await rules.GetAllAsync(default);

        found.Should().ContainSingle().Which.Should().BeEquivalentTo(new { ContentSourceId = Guid.Parse(shop.ContentSource), Domains = new[] { "cdn.example" }, Limit = 3, MinDelay = TimeSpan.FromSeconds(5) });
        (await rules.FindAsync(Guid.Parse(twice.ContentSource), default)).Should().BeNull("two readers are bound to it, so none serves it");

        // The answer is cached for one scan interval, then resolved again.
        var late = await fixture.ContentSourceAsync("site", "late.example.test", "ownFetch");
        clock.Advance(TimeSpan.FromSeconds(59));
        (await rules.GetAllAsync(default)).Should().HaveCount(1);
        clock.Advance(TimeSpan.FromSeconds(2));
        (await rules.GetAllAsync(default)).Select(rule => rule.ContentSourceId).Should().BeEquivalentTo([Guid.Parse(shop.ContentSource), Guid.Parse(late.ContentSource)]);

        // An unavailable source or a retired one holds no rule.
        await fixture.ExecuteAsync("UPDATE scfd.content_source_settings SET status='unavailable' WHERE content_source_id=@source", ("source", Guid.Parse(late.ContentSource)));
        await fixture.ExecuteAsync("UPDATE scfd.content_source_settings SET status='retired' WHERE content_source_id=@source", ("source", Guid.Parse(shop.ContentSource)));
        clock.Advance(TimeSpan.FromMinutes(2));
        (await rules.GetAllAsync(default)).Should().BeEmpty();
    }

    [Fact]
    public async Task ClaimAsync_ShouldLeaseAndRetryByTheApplicationsClock_WhenItMovesWithoutTheDatabases()
    {
        var time = new FakeTimeProvider(DateTimeOffset.UtcNow);
        await using var fixture = await Fixture.CreateAsync(useStartupPackages: false, time);
        var lane = await fixture.ContentSourceAsync("site", "plain.example.test", "ownFetch");
        await fixture.CaptureAsync(lane, "https://plain.example.test/own.png");
        await fixture.QueueAssetsAsync();
        var repository = fixture.Host.Services.GetRequiredService<IContentSourceAssetRepository>();

        var asset = await fixture.ClaimAssetAsync();
        asset.Should().NotBeNull();
        (await fixture.ClaimAssetAsync()).Should().BeNull("the claim leased it");
        time.Advance(TimeSpan.FromMinutes(16));
        (await fixture.ClaimAssetAsync()).Should().NotBeNull("the lease ran out");

        await repository.FinishAsync(asset!.Id, null, TimeSpan.FromHours(1), "fetch_gone", null, default);
        time.Advance(TimeSpan.FromMinutes(59));
        (await fixture.ClaimAssetAsync()).Should().BeNull("the retry is an hour off");
        var deferred = await ReportAsync(fixture, "report");
        time.Advance(TimeSpan.FromMinutes(2));
        var due = await ReportAsync(fixture, "report");

        using var before = JsonDocument.Parse(deferred.Output);
        using var after = JsonDocument.Parse(due.Output);
        before.RootElement.GetProperty("totals").GetProperty("images").GetProperty("deferred").GetInt64().Should().Be(1);
        after.RootElement.GetProperty("totals").GetProperty("images").GetProperty("due").GetInt64().Should().Be(1);
        DateTimeOffset.Parse(after.RootElement.GetProperty("generatedAt").GetString()!)
            .Should().BeCloseTo(fixture.Now, TimeSpan.FromSeconds(1));
        (await fixture.ClaimAssetAsync()).Should().NotBeNull();
    }

    private static FetchResponse Answer(
        FetchRequest request,
        string contentType,
        byte[] body)
    {
        return new()
        {
            OutcomeType = FetchOutcomeType.Ok,
            Document = new FetchedDocument
            {
                RequestUrl = request.Uri, FinalUrl = request.Uri, StatusCode = 200, ContentType = contentType, Body = body, FetchedAtUtc = DateTimeOffset.UtcNow,
            },
        };
    }

    private sealed record Lane(string Tenant, string ContentSource);

    private sealed class Fixture(
        WebApplication host,
        string database,
        FixtureFetcher fetcher,
        FixtureFiles files) : IAsyncDisposable
    {
        public WebApplication Host { get; } = host;
        public string Database => database;
        public FixtureFetcher Fetcher { get; } = fetcher;
        public FixtureFiles Files { get; } = files;
        public FakeTimeProvider Clock { get; } = new(new DateTimeOffset(2026, 10, 27, 9, 0, 0, TimeSpan.Zero));
        public HttpClient Client { get; } = ClientFor(host, "hv_SourceAssetOperatorFixture000000");

        public static Task<Fixture> CreateAsync(params ISourceAdapter[] adapters)
        {
            return CreateAsync(useStartupPackages: false, adapters);
        }

        public static Task<Fixture> CreateAsync(bool useStartupPackages, params ISourceAdapter[] adapters)
        {
            return CreateAsync(useStartupPackages, TimeProvider.System, adapters);
        }

        public static async Task<Fixture> CreateAsync(
            bool useStartupPackages,
            TimeProvider time,
            params ISourceAdapter[] adapters)
        {
            var database = await ContentSourcePostgres.NewDatabaseAsync();
            var builder = TestHostBuilder.Compose(new()
            {
                ["DatabaseSettings:ConnectionString"] = database,
                ["Scfd:Operator:ApiKey"] = "hv_SourceAssetOperatorFixture000000",
                ["Scfd:Assets:Files:BaseAddress"] = "https://files.example.test/",
            });
            // Synthetic scenarios own the whole queue. Startup packages add media rules and favicon jobs.
            if (!useStartupPackages)
                builder.Services.RemoveAll<ContentPackageDeclaration>().RemoveAll<PipelinePlanDeclaration>().RemoveAll<SourceReaderBinding>();
            // Drive the actual durable worker one item at a time, without timers or any outbound HTTP.
            foreach (var service in builder.Services.Where(service => service.ServiceType == typeof(IHostedService)
                && service.ImplementationType == typeof(ContentSourceAssetWorker)).ToArray()) builder.Services.Remove(service);
            var fetcher = new FixtureFetcher();
            var files = new FixtureFiles();
            builder.Services.RemoveAll<IPageFetcher>();
            builder.Services.RemoveAll<IFileUploadsBroker>();
            builder.Services.RemoveAll<IFileStoreBroker>();
            builder.Services.AddSingleton<IPageFetcher>(fetcher).AddSingleton<IFileUploadsBroker>(files).AddSingleton<IFileStoreBroker>(files);
            foreach (var adapter in adapters) builder.Services.AddSharedReader(adapter);
            builder.Services.Replace(ServiceDescriptor.Singleton<IUtcClock>(new UtcClock(time)));
            var host = builder.BuildOwning(database);
            await host.ConfigureAsync();
            await host.StartAsync();

            return new Fixture(host, database, fetcher, files);
        }

        /// <summary>Gets the instant on the host's clock, the one the copy queue is judged at.</summary>
        public DateTimeOffset Now => Host.Services.GetRequiredService<IUtcClock>().UtcNow;

        /// <summary>Gets the host's set of the sources it may collect from.</summary>
        public EligibleContentSources Eligible => Host.Services.GetRequiredService<EligibleContentSources>();

        public async Task QueueAssetsAsync()
        {
            var rules = await Host.Services.GetRequiredService<ContentSourceMediaRules>().GetAllAsync(default);
            await Host.Services.GetRequiredService<IContentSourceAssetRepository>().QueueMissingAsync(rules, Eligible.Ids, default);
        }

        public async Task<ContentSourceAsset?> ClaimAssetAsync()
        {
            var rules = await Host.Services.GetRequiredService<ContentSourceMediaRules>().GetAllAsync(default);
            return await Host.Services.GetRequiredService<IContentSourceAssetRepository>().ClaimAsync(rules, Eligible.Ids, default);
        }

        /// <summary>Declares a website with a pipeline and claims the job of its favicon.</summary>
        public async Task<ContentSourceAsset> FaviconAsync()
        {
            var lane = await ContentSourceAsync("site", "shop.example.test", "official");
            await DataAsync(await Client.PostAsJsonAsync("/api/pipelines", new { contentSourceId = lane.ContentSource }));
            await QueueAssetsAsync();
            var asset = (await ClaimAssetAsync())!;
            asset.IsFavicon.Should().BeTrue();

            return asset;
        }

        public ContentSourceAssetWorker Worker()
        {
            return Worker(NullLogger<ContentSourceAssetWorker>.Instance);
        }

        public ContentSourceAssetWorker Worker(ILogger<ContentSourceAssetWorker> logger)
        {
            return new(Host.Services.GetRequiredService<IContentSourceAssetRepository>(),
                Host.Services.GetRequiredService<IContentSourceImagePolicyRepository>(),
                Host.Services.GetRequiredService<ContentSourceMediaRules>(),
                Host.Services.GetServices<SignedMediaHosts>(), Eligible, Fetcher, Files, new UtcClock(Clock), Clock, new ContentSourceAssetWorkerOptions(), logger);
        }

        public async Task<Lane> ContentSourceAsync(
            string family,
            string handle,
            string posture)
        {
            var tenant = await DataAsync(await Client.PostAsJsonAsync("/api/tenants", new { slug = "assets-" + Guid.NewGuid().ToString("N"), name = "Assets" }));
            string tenantId = tenant.GetProperty("id").GetString()!;

            return new Lane(tenantId, await DeclareContentSourceAsync(family, handle, posture));
        }

        /// <summary>Declares a source in code, under a publisher named after its handle, and returns its id.</summary>
        public async Task<string> DeclareContentSourceAsync(
            string family,
            string handle,
            string posture)
        {
            var spec = family.ToLowerInvariant() switch
            {
                "instagram" => ContentSourceSpecs.Instagram(handle),
                "site" => ContentSourceSpecs.Web(handle, ContentSourceReadMethod.Sitemap),
                _ => ContentSourceSpecs.Web(handle),
            };

            return (await new HostSourceDeclarer(Host.Services).DeclareAsync(spec, handle)).Id.ToString();
        }

        public Task CaptureAsync(Lane lane, params string[] images)
        {
            return CaptureMediaAsync(lane, [.. images.Select(image => ("image", image))]);
        }

        public async Task CaptureMediaAsync(Lane lane, (string Type, string Url)[] items)
        {
            string url = "https://www.instagram.com/p/" + Guid.NewGuid().ToString("N") + "/";
            await DataAsync(await Client.PostAsJsonAsync("/api/posts/captures", new
            {
                contentSourceId = lane.ContentSource,
                capture = new { externalKey = url, url, requestUrl = url, finalUrl = url, httpStatus = 200, capturedAtUtc = DateTimeOffset.UtcNow,
                    body = Convert.ToBase64String(Encoding.UTF8.GetBytes(url)), contentProjection = url, contentType = "text/plain" },
                envelope = new { schema = "wod.post.v1", type = "other", title = url, text = url,
                    media = items.Select(item => new { type = item.Type, url = item.Url }).ToArray(),
                    extraction = new { normVersion = "norm@1", rulesVersion = "rules@1" } },
            }));
        }

        private const string OffKey = "ocharo.assets_off";

        /// <summary>Stamps the source with a catalog entry and records the entry as turned off.</summary>
        public async Task TurnOffAsync(Lane lane)
        {
            await ExecuteAsync("""
                UPDATE scfd.content_source_settings SET catalog_key=@key WHERE content_source_id=@source;
                INSERT INTO scfd.catalog_sources(key,is_turned_on,updated_by) VALUES (@key,false,'subject-1') ON CONFLICT (key) DO UPDATE SET is_turned_on=false
                """, ("key", OffKey), ("source", Guid.Parse(lane.ContentSource)));
        }

        public Task TurnOnAsync()
        {
            return ExecuteAsync(
                "UPDATE scfd.catalog_sources SET is_turned_on=true WHERE key=@key", ("key", OffKey));
        }

        /// <summary>Queues images no post of the source holds, each due for a day.</summary>
        public Task QueueUnwantedAsync(Lane lane, int count)
        {
            return ExecuteAsync("""
                INSERT INTO scfd.source_assets(id,content_source_id,kind,origin_url,retry_at)
                SELECT gen_random_uuid(),@source,'image','https://scontent.example.cdninstagram.com/unwanted-' || n || '.jpg',@due
                FROM generate_series(1,@count) n
                """, ("source", Guid.Parse(lane.ContentSource)), ("count", count), ("due", Now.AddDays(-1)));
        }

        /// <summary>Makes every open copy due, as the hour a claim puts an unwanted one off by does.</summary>
        public Task PassTheHourAsync()
        {
            return ExecuteAsync(
                "UPDATE scfd.source_assets SET retry_at=retry_at-interval '1 hour' WHERE file_id IS NULL");
        }

        public async Task<HttpClient> ReaderAsync(string tenant, string scope)
        {
            var key = await DataAsync(await Client.PostAsJsonAsync($"/api/tenants/{tenant}/api-keys", new { name = "Asset reader", scopes = new[] { scope } }));

            return ClientFor(Host, key.GetProperty("secret").GetString()!);
        }

        public async Task ExecuteAsync(string sql, params (string Key, object Value)[] parameters)
        {
            await using var connection = new NpgsqlConnection(database);
            await connection.OpenAsync();
            await using var command = new NpgsqlCommand(sql, connection);
            foreach (var (key, value) in parameters) command.Parameters.AddWithValue(key, value);
            await command.ExecuteNonQueryAsync();
        }

        public async Task<T> ScalarAsync<T>(string sql)
        {
            await using var connection = new NpgsqlConnection(database);
            await connection.OpenAsync();
            await using var command = new NpgsqlCommand(sql, connection);

            return (T)(await command.ExecuteScalarAsync())!;
        }

        private static HttpClient ClientFor(WebApplication host, string key)
        {
            var client = host.GetTestClient();
            client.DefaultRequestHeaders.Add("X-Api-Key", key);
            return client;
        }

        public async ValueTask DisposeAsync() { Client.Dispose(); await Host.DisposeAsync(); }
    }

    /// <summary>Serves one source handle and declares the media hosts its images may be copied from.</summary>
    private sealed class MediaAdapter(string handle, ContentSourceMediaHosts? media) : ISourceAdapter
    {
        public string Key { get; } = "media-fixture-" + Guid.NewGuid().ToString("N");

        public bool CanServe(ContentSourceModel source)
        {
            return source.Url.IdnHost == handle || source.Url.AbsolutePath.Trim('/') == handle;
        }

        public AdapterDescriptor Describe(ContentSourceModel source)
        {
            return new()
            {
                Media = media, Steps = [], Plans = new Dictionary<WorkType, IReadOnlyList<string>>(),
            };
        }
    }

    private sealed class FixtureFetcher : IPageFetcher
    {
        public static byte[] Png { get; } = Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mP8/x8AAwMCAO+aZfoAAAAASUVORK5CYII=");
        public List<FetchRequest> Requests { get; } = [];
        public string ContentType { get; set; } = "image/png";
        public byte[] Body { get; set; } = Png;
        public Uri? FinalUrl { get; set; }
        public FetchOutcomeType OutcomeType { get; set; } = FetchOutcomeType.Ok;
        /// <summary>Gets or sets what happens while a request is in flight.</summary>
        public Action? OnRequest { get; set; }
        /// <summary>Gets or sets the answer that replaces the fixture's own for a request; null keeps the fixture's.</summary>
        public Func<FetchRequest, FetchResponse?>? Reply { get; set; }
        public Task<FetchResponse> FetchAsync(FetchRequest request, CancellationToken cancellationToken = default)
        {
            Requests.Add(request);
            OnRequest?.Invoke();
            if (Reply?.Invoke(request) is { } reply)
                return Task.FromResult(reply);

            if (OutcomeType != FetchOutcomeType.Ok)
                return Task.FromResult(new FetchResponse { OutcomeType = OutcomeType });

            return Task.FromResult(new FetchResponse { OutcomeType = FetchOutcomeType.Ok, Document = new FetchedDocument
            {
                RequestUrl = request.Uri, FinalUrl = FinalUrl ?? request.Uri, StatusCode = 200, ContentType = ContentType,
                Body = Body, FetchedAtUtc = DateTimeOffset.UtcNow,
            } });
        }
    }

    private sealed class FixtureFiles : IFileUploadsBroker, IFileStoreBroker
    {
        /// <summary>Gets the worker's source asset uploads.</summary>
        public List<UploadSpec> Uploads { get; } = [];
        /// <summary>Gets the publisher logos uploaded, by the host's package sync or a test's declaration.</summary>
        public List<UploadSpec> LogoUploads { get; } = [];
        public List<string> RequestedPresets { get; } = [];
        public bool IsDeclining { get; set; }
        private readonly Dictionary<FileId, byte[]> _content = [];
        public async Task<Result<FileModel>> UploadAsync(
            Stream stream,
            UploadSpec spec,
            CancellationToken cancellationToken = default)
        {
            if (IsDeclining)
                return Result<FileModel>.Fail(AppErrorFactory.Validation("The Files fixture declined the upload."));

            using var bytes = new MemoryStream();
            await stream.CopyToAsync(bytes, cancellationToken);
            var id = new FileId(Guid.NewGuid());
            _content[id] = bytes.ToArray();
            if (spec.IdempotencyKey?.StartsWith("eca:content-publisher-logo:", StringComparison.Ordinal) == true)
                LogoUploads.Add(spec);
            else
                Uploads.Add(spec);
            return Result<FileModel>.Ok(new FileModel
            {
                Id = id, TenantId = "fixture", Name = spec.Name, ContentType = spec.ContentType!, Kind = FileKind.Image,
                Size = bytes.Length, Sha256 = Convert.ToHexStringLower(SHA256.HashData(_content[id])), Visibility = spec.Visibility,
                State = FileState.Ready, CreatedAtUtc = DateTimeOffset.UtcNow,
            });
        }

        public Task<Result<FileContent>> OpenReadAsync(
            FileId id,
            ByteRange? range = null,
            CancellationToken cancellationToken = default)
        {
            return Task.FromResult(Result<FileContent>.Ok(new FileContent(new MemoryStream(_content[id]), "image/png", _content[id].Length, _content[id].Length, null)));
        }

        public Task<Result<FileContent>> OpenImageAsync(
            FileId id,
            string preset,
            CancellationToken cancellationToken = default)
        {
            RequestedPresets.Add(preset);
            return OpenReadAsync(id, cancellationToken: cancellationToken);
        }

        public Task<Result<FileModel>> GetAsync(FileId id, CancellationToken cancellationToken = default)
        {
            throw new NotSupportedException();
        }

        public Task<Result<FilePage>> ListAsync(FileQuery query, CancellationToken cancellationToken = default)
        {
            throw new NotSupportedException();
        }

        public Task<Result<FileModel>> UpdateAsync(
            FileId id,
            FilePatch patch,
            CancellationToken cancellationToken = default)
        {
            throw new NotSupportedException();
        }

        public Task<Result<FileModel>> DeleteAsync(FileId id, CancellationToken cancellationToken = default)
        {
            throw new NotSupportedException();
        }

        public Task<Result<FileModel>> RestoreAsync(FileId id, CancellationToken cancellationToken = default)
        {
            throw new NotSupportedException();
        }
    }
}
