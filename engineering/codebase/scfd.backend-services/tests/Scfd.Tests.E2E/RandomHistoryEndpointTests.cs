using System.Diagnostics;
using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using AwesomeAssertions;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Scfd.Api;
using Scfd.Tests.Shared;
using WoD.Sdk.Beta.Be.Identity.ApiKeys;
using WoD.Sdk.Beta.Be.Scfd.Collection.Readers;
using WoD.Sdk.Beta.Be.Scfd.Delivery;
using WoD.Sdk.Beta.Be.Scfd.Delivery.Enums;
using WoD.Sdk.Beta.Be.Scfd.Extraction;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.Scfd.Posts;
using WoD.Sdk.Beta.Be.Scfd.Posts.Enums;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.Testing;
using static Scfd.Tests.Shared.ApiResponses;
using Capture = WoD.Sdk.Beta.Be.Scfd.Collection.Readers.Capture;

namespace Scfd.Tests.E2E;

/// <summary>Plays random histories over HTTP: what each reader holds at the end is what the host serves.</summary>
public sealed class RandomHistoryEndpointTests
{
    private static readonly DateTimeOffset Start = new(2026, 11, 20, 9, 0, 0, TimeSpan.Zero);

    [Theory]
    [InlineData(1, 80)]
    [InlineData(7, 80)]
    [InlineData(19, 80)]
    public async Task Readers_ShouldHoldWhatTheHostServes_WhenARandomHistoryEnds(int seed, int steps)
    {
        await using var database = (await PostgresServer.SharedAsync()).NewDatabase("random-history");
        await using var host = ScfdApiFixture.CreateHost(database, startAt: Start);
        using var client = host.CreateClient();
        client.DefaultRequestHeaders.Add(ApiKeyAuthenticationDefaults.HeaderName, ScfdApiFixture.OperatorKey);
        var history = await History.StartAsync(host, client, new Random(seed));

        for (int step = 0; step < steps; step++)
            await history.StepAsync();

        await history.SettleAsync($"seed {seed} after {steps} steps");
    }

    /// <summary>Represents one subscription, its cursor and every event its pages brought.</summary>
    private sealed class Reader(
        Guid id,
        bool isSelector,
        Func<PostModel, bool> isWanted)
    {
        public Guid Id { get; } = id;
        public bool IsSelector { get; } = isSelector;
        public Func<PostModel, bool> IsWanted { get; set; } = isWanted;
        public string? Cursor { get; set; }
        public List<DeliveryEvent> Events { get; } = [];
        public IReadOnlyList<DeliveryEvent> Lost { get; set; } = [];
    }

    /// <summary>Holds the client's side of a history: two sources, their readers, and the merges it asked for.</summary>
    private sealed class History(
        WebApiTestHost<Program> host,
        HttpClient client,
        Random random,
        JsonSerializerOptions wire)
    {
        private readonly List<string> _steps = [];
        private readonly List<Reader> _readers = [];
        private readonly List<Guid> _merges = [];
        private Guid[] _sources = [];
        private Guid[] _pipelines = [];
        private Guid _tenant;

        public static async Task<History> StartAsync(
            WebApiTestHost<Program> host,
            HttpClient client,
            Random random)
        {
            var history = new History(host, client, random, host.Services.GetRequiredService<IOptions<JsonOptions>>().Value.JsonSerializerOptions);
            history._tenant = await history.CreateAsync("/api/tenants", new { slug = "random-history", name = "Random history" });
            var declarer = new HostSourceDeclarer(host.Services);
            history._sources = [(await declarer.DeclareSiteAsync("first.example.test")).Id, (await declarer.DeclareSiteAsync("second.example.test")).Id];
            history._pipelines =
            [
                await history.CreateAsync("/api/pipelines", new PipelineDeclaration { ContentSourceId = history._sources[0] }),
                await history.CreateAsync("/api/pipelines", new PipelineDeclaration { ContentSourceId = history._sources[1] }),
            ];
            await history.SubscribeAsync(isSelector: false);
            await history.SubscribeAsync(isSelector: true);

            return history;
        }

        /// <summary>Makes one random call of a publisher, an operator or a reader.</summary>
        public async Task StepAsync()
        {
            host.Clock.Advance(TimeSpan.FromSeconds(random.Next(1, 90)));
            _steps.Add(await CallAsync(random.Next(100)));
        }

        /// <summary>Reads every log to its end and compares it, and the catalog's pages, with the stored posts.</summary>
        public async Task SettleAsync(string because)
        {
            because = $"{because}: {string.Join("; ", _steps)}";
            var posts = await PostsAsync();
            // A row is readable once no older transaction runs on the shared server, so a log may lag its writes.
            var elapsed = Stopwatch.StartNew();
            string[] differences;
            while (true)
            {
                foreach (var reader in _readers)
                    while (await PullAsync(reader, isKept: true, limit: 100)) { }
                differences = [.. _readers.SelectMany(reader => Differences(reader, posts))];
                if (differences.Length == 0 || elapsed.Elapsed > TimeSpan.FromSeconds(20))
                    break;

                // The host refuses a caller after 600 requests a minute.
                await Task.Delay(TimeSpan.FromSeconds(1));
            }

            differences.Should().BeEmpty(because);
            foreach (var reader in _readers)
            {
                var replay = await GetAsync<CursorPage<DeliveryEvent>>($"/api/subscriptions/{reader.Id}/events?limit=500");
                replay.HasMore.Should().BeFalse();
                replay.Data.Select(item => item.EventId).Should().Equal(reader.Events.Select(item => item.EventId), because);
                reader.Events.Select(item => item.EventId).Should().OnlyHaveUniqueItems(because);
            }
            foreach (var source in _sources)
                await CompareCatalogAsync(source, posts, because);
        }

        private async Task<string> CallAsync(int roll)
        {
            if (roll < 36) return await CaptureAsync();
            if (roll < 50) return await ObserveAsync();
            if (roll < 62) return await MergeAsync();
            if (roll < 72) return await UnmergeAsync();
            if (roll < 80) return await SetSelectorAsync();
            if (roll < 84) return await SubscribeAsync(random.Next(2) == 0);

            var reader = _readers[random.Next(_readers.Count)];
            bool isKept = random.Next(4) > 0;
            await PullAsync(reader, isKept, random.Next(1, 8));

            return isKept ? "a pull" : "a pull whose answer is lost";
        }

        /// <summary>Publishes or edits one of eight pages; four pages of two sites may carry one text.</summary>
        private async Task<string> CaptureAsync()
        {
            int key = random.Next(8);
            int version = random.Next(3);
            string title = $"Group {key % 2}";
            string text = $"Version {version} of group {key % 2} in a long advertisement text that is longer than sixty-four characters.";
            string projection = $"{title}\n{text}";
            string url = $"https://{(key < 4 ? "first" : "second")}.example.test/{key}";
            await PostAsync("/api/posts/captures", new SaveCaptureRequest
            {
                ContentSourceId = _sources[key / 4],
                Capture = new Capture
                {
                    ExternalKey = $"k{key}", Url = url, RequestUrl = url, FinalUrl = url, HttpStatus = 200, ContentType = "text/html",
                    CapturedAtUtc = host.Clock.GetUtcNow(), Body = Encoding.UTF8.GetBytes(projection), ContentProjection = projection,
                },
                Envelope = new PostEnvelope
                {
                    Type = PostType.News, Title = title, Text = text, Extraction = new ExtractionStamp { NormVersion = "norm@1", RulesVersion = "rules@1" },
                },
            });

            return $"k{key} says version {version}";
        }

        private async Task<string> ObserveAsync()
        {
            int key = random.Next(8);
            var (signal, reason) = random.Next(3) switch
            {
                0 => (LinkSignalType.StrongNegative, "direct_410"), 1 => (LinkSignalType.StrongNegative, "direct_404"), _ => (LinkSignalType.Present, "seen_again"),
            };
            var status = await PostAsync("/api/posts/observations", new LinkObservationRequest
            {
                ContentSourceId = _sources[key / 4],
                Observation = new LinkObservation { ExternalKey = $"k{key}", SignalType = signal, Reason = reason },
            }, HttpStatusCode.NotFound);

            return $"k{key} answers {reason} ({status})";
        }

        private async Task<string> MergeAsync()
        {
            Guid[] posts = [.. (await PostsAsync()).Keys.Order()];
            if (posts.Length < 2)
                return "nothing";

            random.Shuffle(posts);
            using var response = await client.PostAsJsonAsync("/api/post-merges", new MergePostsRequest { SurvivorId = posts[0], LoserId = posts[1] }, wire);
            // A post that is part of a standing merge takes no second one.
            if (response.StatusCode != HttpStatusCode.Conflict)
                _merges.Add((await DataAsync(response)).GetProperty("id").GetGuid());

            return $"a merge ({response.StatusCode})";
        }

        private async Task<string> UnmergeAsync()
        {
            if (_merges.Count == 0)
                return "nothing";

            using var response = await client.DeleteAsync($"/api/post-merges/{_merges[random.Next(_merges.Count)]}");
            response.StatusCode.Should().BeOneOf([HttpStatusCode.OK, HttpStatusCode.Conflict], await response.Content.ReadAsStringAsync());

            return $"an unmerge ({response.StatusCode})";
        }

        private async Task<string> SubscribeAsync(bool isSelector)
        {
            string name = $"reader-{_readers.Count}";
            var (selector, isWanted, wants) = Selector();
            int source = random.Next(2);
            var id = await CreateAsync("/api/subscriptions", new SubscriptionDeclaration
            {
                TenantId = _tenant, Name = isSelector ? name : null, Selector = isSelector ? selector : null,
                PipelineId = isSelector ? null : _pipelines[source], Context = new Dictionary<string, string> { ["reader"] = name },
            });
            _readers.Add(new Reader(id, isSelector, isSelector ? isWanted : post => IsFrom(post, _sources[source])));

            return $"{name} subscribes to {(isSelector ? wants : $"pipeline {source}")}";
        }

        private async Task<string> SetSelectorAsync()
        {
            Reader[] selectors = [.. _readers.Where(reader => reader.IsSelector)];
            var reader = selectors[random.Next(selectors.Length)];
            var (selector, isWanted, wants) = Selector();
            using var response = await client.PutAsJsonAsync($"/api/subscriptions/{reader.Id}/selector", new SelectorUpdate { Selector = selector }, wire);
            await DataAsync(response);
            reader.IsWanted = isWanted;

            return $"reader-{_readers.IndexOf(reader)} turns to {wants}";
        }

        /// <summary>Draws a selector: every post, or those of one source, or those another source shows too.</summary>
        private (SubscriptionSelector Selector, Func<PostModel, bool> IsWanted, string Name) Selector()
        {
            int source = random.Next(2);
            SelectorContentSourceRef[] refs = [new() { ContentSourceId = _sources[source] }];

            return random.Next(3) switch
            {
                0 => (new(), _ => true, "every post"),
                1 => (new() { ContentSources = new() { Include = refs } }, post => IsFrom(post, _sources[source]), $"source {source}"),
                _ => (new() { ContentSources = new() { Exclude = refs } }, post => IsFrom(post, _sources[1 - source]), $"all but source {source}"),
            };
        }

        /// <summary>Pulls one page; a lost answer leaves the cursor, and its events must come again.</summary>
        /// <returns>Whether the log holds more.</returns>
        private async Task<bool> PullAsync(
            Reader reader,
            bool isKept,
            int limit)
        {
            string cursor = reader.Cursor is null ? "" : "&cursor=" + Uri.EscapeDataString(reader.Cursor);
            var page = await GetAsync<CursorPage<DeliveryEvent>>($"/api/subscriptions/{reader.Id}/events?limit={limit}{cursor}");

            page.Data.Zip(reader.Lost).Should().OnlyContain(pair => pair.First.EventId == pair.Second.EventId, "a cursor replays its events in their order");
            page.Data.Should().OnlyContain(item => item.SubscriptionId == reader.Id && item.PostId != null && item.Data != null);
            reader.Lost = isKept ? [] : page.Data;
            if (!isKept)
                return page.HasMore;

            reader.Cursor = page.Next;
            reader.Events.AddRange(page.Data);

            return page.HasMore;
        }

        /// <summary>Lists what a reader that keeps each post's newest event has wrong about the stored posts.</summary>
        private IEnumerable<string> Differences(Reader reader, IReadOnlyDictionary<Guid, PostModel> posts)
        {
            string name = $"reader-{_readers.IndexOf(reader)}";
            var logs = reader.Events.ToLookup(item => item.PostId!.Value);

            foreach (var post in posts.Values)
            {
                var content = logs[post.Id].LastOrDefault(item => item.Type is DeliveryEventType.PostNew or DeliveryEventType.PostChanged or DeliveryEventType.PostUnmatched);
                bool isHeld = content is not null && content.Type != DeliveryEventType.PostUnmatched;

                if (!isHeld && post.Status == PostStatus.Live && reader.IsWanted(post))
                    yield return $"{name} misses {Say(post)}";
                else if (isHeld && reader.IsSelector && !reader.IsWanted(post))
                    yield return $"{name} keeps {Say(post)}";
                else if (isHeld && logs[post.Id].Last().Data!.Value.Deserialize<PostModel>(wire) is { } held && Say(held) != Say(post))
                    yield return $"{name} holds {Say(held)} for {Say(post)}";
            }
            foreach (var log in logs.Where(log => !posts.ContainsKey(log.Key) && log.Last().Type != DeliveryEventType.PostMerged))
                yield return $"{name} was not told that {log.Key} is merged";
        }

        private static string Say(PostModel post)
        {
            return string.Create(CultureInfo.InvariantCulture,
                $"{post.Id} at {post.Revision}, {post.Status}, '{post.Base.Title}: {post.Base.Text}', {string.Join(' ', post.Links.Select(link => $"{link.ExternalKey}={link.Status}").Order())}");
        }

        private static bool IsFrom(PostModel post, Guid source)
        {
            return post.Links.Any(link => link.ContentSourceId == source);
        }

        private async Task CompareCatalogAsync(
            Guid source,
            IReadOnlyDictionary<Guid, PostModel> posts,
            string because)
        {
            PostModel[] expected = [.. posts.Values.Where(post => IsFrom(post, source))];
            var shown = await PagesAsync(source, new Dictionary<string, IReadOnlyList<string>>(), because);
            var listed = await GetAsync<IReadOnlyList<ContentSourcePostModel>>($"/api/content-sources/{source}/posts?limit=500");

            shown.Select(Row).Should().BeEquivalentTo(expected.Select(post => (post.Id, post.Revision, post.Status, post.Base.Title!)), because);
            listed.Select(Row).Should().BeEquivalentTo(shown.Select(Row), because);
            foreach (var isLive in new[] { true, false })
                (await PagesAsync(source, new Dictionary<string, IReadOnlyList<string>> { [ContentSourcePostFilterKeys.Availability] = [isLive ? "live" : "gone"] }, because))
                    .Select(post => post.PostId).Should().BeEquivalentTo(expected.Where(post => post.Status != PostStatus.Gone == isLive).Select(post => post.Id), because);

            static (Guid, int, PostStatus, string) Row(ContentSourcePostModel post)
            {
                return (post.PostId, post.Revision, post.Status, post.Title);
            }
        }

        /// <summary>Walks a source's posts by the cursor in small pages; every page tells the same count.</summary>
        private async Task<List<ContentSourcePostModel>> PagesAsync(
            Guid source,
            IReadOnlyDictionary<string, IReadOnlyList<string>> filters,
            string because)
        {
            var shown = new List<ContentSourcePostModel>();
            string? cursor = null;
            int matched;
            do
            {
                using var response = await client.PostAsJsonAsync($"/api/content-sources/{source}/posts/query",
                    new ContentSourcePostQuery { Limit = 2, Cursor = cursor, Filters = filters }, wire);
                var page = (await DataAsync(response)).Deserialize<ContentSourcePostPage>(wire)!;
                shown.AddRange(page.Items);
                (cursor, matched) = (page.NextCursor, page.Matched);
            }
            while (cursor is not null && shown.Count <= matched);

            shown.Should().HaveCount(matched, because);
            shown.Select(post => post.PostId).Should().OnlyHaveUniqueItems(because);

            return shown;
        }

        private async Task<IReadOnlyDictionary<Guid, PostModel>> PostsAsync()
        {
            return (await GetAsync<IReadOnlyList<PostModel>>("/api/posts?limit=500")).ToDictionary(post => post.Id);
        }

        private async Task<T> GetAsync<T>(string path)
        {
            using var response = await client.GetAsync(path);

            return (await DataAsync(response)).Deserialize<T>(wire)!;
        }

        private async Task<Guid> CreateAsync<T>(string path, T body)
        {
            using var response = await client.PostAsJsonAsync(path, body, wire);

            return (await DataAsync(response)).GetProperty("id").GetGuid();
        }

        private async Task<HttpStatusCode> PostAsync<T>(
            string path,
            T body,
            HttpStatusCode allowed = HttpStatusCode.OK)
        {
            using var response = await client.PostAsJsonAsync(path, body, wire);
            response.StatusCode.Should().BeOneOf([HttpStatusCode.OK, allowed], await response.Content.ReadAsStringAsync());

            return response.StatusCode;
        }
    }
}
