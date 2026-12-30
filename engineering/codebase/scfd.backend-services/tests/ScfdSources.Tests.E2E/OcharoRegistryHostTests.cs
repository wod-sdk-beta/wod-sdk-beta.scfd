using WoD.Sdk.Beta.Be.Files.Testing.Fakes;
using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using AwesomeAssertions;
using Scfd.Tests.Shared;
using Scfd.Api.Configurations;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using WoD.Sdk.Beta.Be.Scfd.Collection.Fetching;
using WoD.Sdk.Beta.Be.Scfd.Module.Engine;
using WoD.Sdk.Beta.Be.Scfd.Collection.Readers;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.Scfd.Steps;
using WoD.Sdk.Beta.Be.ScfdAdapters.Module.Ocharo;
using WoD.Sdk.Beta.Be.ScfdAdapters.Telegram;
using static Scfd.Tests.Shared.ApiResponses;

namespace ScfdSources.Tests.E2E;

public sealed class OcharoRegistryHostTests
{
    [Fact]
    public async Task Operator_ShouldBeToldEachBrokenField_WhenASetupOrAPipelineBreaksARule()
    {
        const string operatorKey = "hv_OcharoRegistryTestOperator000000";
        await using var database = await ContentSourcePostgres.NewDatabaseAsync();
        var builder = TestHostBuilder.Compose(new()
        {
            ["DatabaseSettings:ConnectionString"] = database,
            ["Scfd:Operator:ApiKey"] = operatorKey,
        });
        builder.Services.AddEveryRegisteredSource(builder.Configuration);
        await using var host = builder.Build();
        await host.ConfigureAsync();
        await host.StartAsync();
        using HttpClient client = host.GetTestClient();
        client.DefaultRequestHeaders.Add("X-Api-Key", operatorKey);
        var selection = new { contentPublisherIds = new[] { "caex", "nobody", "caex" }, shouldResetSelector = true };

        (await client.FieldErrorsAsync(HttpMethod.Post, "/api/ocharo/content-sources/setup", selection, "ru")).Should().Equal(
            ("contentPublisherIds[1]", "ocharo.publisher_unknown", "Выбирайте идентификаторы издателей из реестра источников Ocharo."),
            ("contentPublisherIds[2]", "ocharo.publisher_repeated", "Укажите каждого издателя один раз."),
            ("shouldResetSelector", "ocharo.selector_reset_without_selector",
                "Для сброса выборки нужна сама выборка: запросите и то и другое."));

        var telegram = OcharoContentSourceRegistry.Current.Routes(includeInstagram: false)
            .First(route => route.Channel.AdapterKey == TelegramSourceAdapter.AdapterKey);
        string key = OcharoContentSourceProvisioner.SpecOf(telegram)!.Key.Value;
        var contentSourceId = (await DataAsync(await client.GetAsync("/api/content-sources"))).EnumerateArray()
            .Single(source => source.GetProperty("key").GetString() == key).GetProperty("id").GetGuid();
        var pipeline = new { contentSourceId, scope = new { url = "https://t.me/s/another_channel" } };

        (await client.FieldErrorsAsync(HttpMethod.Post, "/api/pipelines", pipeline, null)).Should().Equal(("scope.url",
            "pipelines.telegram_scope_unsupported",
            "Telegram pipelines read the source's own channel preview, https://t.me/s/{username}, without query overrides or path restriction."));
    }

    [Fact]
    public async Task Operator_ShouldPullReviewableCalendarRevisions_WhenAPublisherIsProvisioned()
    {
        const string operatorKey = "hv_OcharoRegistryTestOperator000000";
        var fetcher = new CalendarFixtureFetcher();
        await using var database = await ContentSourcePostgres.NewDatabaseAsync();
        var builder = TestHostBuilder.Compose(new()
        {
            ["DatabaseSettings:ConnectionString"] = database,
            ["Scfd:Operator:ApiKey"] = operatorKey,
        });
        builder.Services.AddEveryRegisteredSource(builder.Configuration);
        builder.Services.RemoveAll<IPageFetcher>();
        builder.Services.AddSingleton<IPageFetcher>(fetcher);

        await using var host = builder.Build();
        await host.ConfigureAsync();
        await host.StartAsync();

        using HttpClient client = host.GetTestClient();
        (await client.GetAsync("/api/ocharo/content-sources/registry")).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        client.DefaultRequestHeaders.Add("X-Api-Key", operatorKey);
        var registry = await DataAsync(await client.GetAsync("/api/ocharo/content-sources/registry"));

        registry.GetProperty("format").GetString().Should().Be("ocharo.event-sources.v1");
        registry.GetProperty("contentPublishers").GetArrayLength().Should().Be(125);
        (await DataAsync(await client.GetAsync("/api/tenants"))).GetArrayLength().Should().Be(0);

        var selection = new { contentPublisherIds = new[] { "caex" } };
        var route = (await DataAsync(await client.PostAsJsonAsync("/api/ocharo/content-sources/setup", selection)))
            .GetProperty("contentSources").EnumerateArray().Single(item => item.GetProperty("channelId").GetString() == "calendar");

        route.GetProperty("contentPublisherId").GetString().Should().Be("caex");
        string pipelineId = route.GetProperty("pipelineId").GetString()!;
        string subscriptionId = route.GetProperty("subscriptionId").GetString()!;
        var repeated = (await DataAsync(await client.PostAsJsonAsync("/api/ocharo/content-sources/setup", selection)))
            .GetProperty("contentSources").EnumerateArray().Single(item => item.GetProperty("channelId").GetString() == "calendar");

        repeated.GetProperty("subscriptionId").GetString().Should().Be(subscriptionId);
        fetcher.Calls.Should().Be(0);

        await RunAsync(client, host.Services, pipelineId);
        string pullUrl = $"/api/subscriptions/{subscriptionId}/events";
        var first = await PullAsync(client, pullUrl);
        var delivery = first.GetProperty("data").EnumerateArray().Should().ContainSingle().Subject;
        var payload = delivery.GetProperty("data");
        delivery.GetProperty("context").GetProperty("contentPublisher").GetString().Should().Be("caex");
        delivery.GetProperty("context").GetProperty("contentSourceChannel").GetString().Should().Be("calendar");
        delivery.GetProperty("context").TryGetProperty("review", out _).Should().BeFalse();
        payload.GetProperty("schema").GetString().Should().Be("wod.event.v1");
        payload.GetProperty("title").GetString().Should().Be("TITF 2026");
        payload.GetProperty("starts").GetProperty("value").GetString().Should().StartWith("2026-11-25");
        payload.GetProperty("schemaOrg").GetProperty("caex").GetProperty("calendarUrl").GetString()
            .Should().Be("https://caexuzbekistan.com/events-calendar/");

        fetcher.Dates = "November 26–28, 2026";
        await RunAsync(client, host.Services, pipelineId);
        var next = await PullAsync(client, $"{pullUrl}?cursor={Uri.EscapeDataString(first.GetProperty("next").GetString()!)}");
        var correction = next.GetProperty("data").EnumerateArray().Should().ContainSingle().Subject;
        correction.GetProperty("postId").GetGuid().Should().Be(delivery.GetProperty("postId").GetGuid());
        correction.GetProperty("revision").GetInt32().Should().BeGreaterThan(delivery.GetProperty("revision").GetInt32());
        correction.GetProperty("data").GetProperty("starts").GetProperty("value").GetString().Should().StartWith("2026-11-26");
        fetcher.Calls.Should().Be(2);
    }

    private static async Task RunAsync(
        HttpClient client,
        IServiceProvider services,
        string pipelineId)
    {
        var run = await DataAsync(await client.PostAsJsonAsync("/api/runs", new { pipelineId }));
        await using var scope = services.CreateAsyncScope();
        var engine = scope.ServiceProvider.GetRequiredService<ScfdEngine>();
        (await engine.ProcessNextAsync()).Should().BeTrue();
        (await engine.ProcessNextAsync()).Should().BeFalse();

        var completed = await DataAsync(await client.GetAsync($"/api/runs/{run.GetProperty("id").GetString()}"));

        completed.GetProperty("status").GetString().Should().Be("completed");
    }

    private static async Task<JsonElement> PullAsync(HttpClient client, string url)
    {
        // A pull reads below the oldest open transaction, so a concurrent one can briefly hide a committed event.
        for (var attempt = 1; ; attempt++)
        {
            var page = await DataAsync(await client.GetAsync(url));

            if (page.GetProperty("data").GetArrayLength() > 0)
                return page;
            if (attempt == 240)
                throw new TimeoutException($"No awaited page within a minute: {page.GetRawText()}");

            await Task.Delay(TimeSpan.FromMilliseconds(250));
        }
    }

    private sealed class CalendarFixtureFetcher : IPageFetcher
    {
        internal string Dates { get; set; } = "November 25–27, 2026";
        internal int Calls { get; private set; }

        public Task<FetchResponse> FetchAsync(FetchRequest request, CancellationToken cancellationToken = default)
        {
            Calls++;
            request.Uri.AbsoluteUri.Should().Be("https://caexuzbekistan.com/events-calendar/");
            request.RobotsPolicyType.Should().Be(RobotsPolicyType.Obey);
            request.DestinationPolicy!.IsAllowed(new Uri("https://titf.uz/")).Should().BeFalse();
            byte[] bytes = Encoding.UTF8.GetBytes($"""
                <li><div class="caex-event-row">
                    <h3 class="wp-block-post-title"><a href="/2026/09/02/titf-2026/">TITF 2026</a></h3>
                    <p class="caex-event-row-date">{Dates}</p>
                    <p class="caex-event-row-organizer">Iteca Exhibitions</p>
                </div></li>
                <li><div class="caex-event-row">
                    <h3 class="wp-block-post-title"><a href="/2026/09/03/mebel-decor/">Mebel &amp; Décor</a></h3>
                    <p class="caex-event-row-date">May 20–22, 2027</p>
                </div></li>
                """);
            return Task.FromResult(new FetchResponse
            {
                OutcomeType = FetchOutcomeType.Ok,
                ResourceUsage = new() { Requests = 1, Bytes = bytes.Length },
                Document = new()
                {
                    RequestUrl = request.Uri, FinalUrl = request.Uri, StatusCode = 200,
                    ContentType = "text/html", Body = bytes, FetchedAtUtc = DateTimeOffset.UtcNow,
                },
            });
        }
    }
}
