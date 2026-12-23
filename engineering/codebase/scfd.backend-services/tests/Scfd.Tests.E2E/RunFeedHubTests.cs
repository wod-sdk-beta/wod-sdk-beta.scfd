using System.Diagnostics;
using System.Net;
using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using System.Threading.Channels;
using AwesomeAssertions;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Scfd.Tests.Shared;
using WoD.Sdk.Beta.Be.Identity.ApiKeys;
using WoD.Sdk.Beta.Be.Scfd.Hosting.Realtime;
using WoD.Sdk.Beta.Be.Scfd.Module.Engine;

namespace Scfd.Tests.E2E;

/// <summary>Checks the SCFD hub through the real API: negotiate and WebSockets, the key gate and the run hint.</summary>
[Collection(ScfdApiCollection.Name)]
public sealed class RunFeedHubTests(ScfdApiFixture fixture)
{
    private static readonly TimeSpan Within = TimeSpan.FromSeconds(10);

    [Theory]
    [InlineData("Scfd:RunFeed:ReconnectDelay", "00:00:00")]
    [InlineData("Scfd:RunFeed:SubscriberCapacity", "0")]
    public async Task Startup_ShouldRefuse_WhenARunFeedSettingIsInvalid(string key, string value)
    {
        var database = (await PostgresServer.SharedAsync()).NewDatabase("run_feed_settings");
        await using var host = ScfdApiFixture.CreateHost(database, new Dictionary<string, string?> { [key] = value });

        Action start = () => host.CreateClient().Dispose();

        start.Should().Throw<OptionsValidationException>("a host that answers healthy and then stops passes a rollout check");
        PostgresServer.ClearPool(database);
    }

    [Fact]
    public async Task Hub_ShouldPushRunChanged_ToAKeyedClient_ForARunItStarts()
    {
        using var operatorClient = fixture.CreateClient(ScfdApiFixture.OperatorKey);
        var contentSourceId = await fixture.DeclareContentSourceAsync("feed-" + Unique() + ".example");
        var pipeline = await DataAsync(await PostAsync(operatorClient, "/api/pipelines", new { contentSourceId }));
        var pipelineId = pipeline.GetProperty("id").GetString()!;
        // A run queued before the listener holds its LISTEN would announce nothing.
        await fixture.Host.Services.GetRequiredService<PostgresRunChangeFeed>().Listening.WaitAsync(Within);
        var received = new TaskCompletionSource<JsonElement>(TaskCreationOptions.RunContinuationsAsynchronously);
        await using var connection = Connect(ScfdApiFixture.OperatorKey);
        connection.On<JsonElement>("RunChanged", message => received.TrySetResult(message.Clone()));
        await connection.StartAsync();

        var run = await DataAsync(await PostAsync(operatorClient, "/api/runs", new { pipelineId }));
        var message = await received.Task.WaitAsync(Within);

        message.GetProperty("runId").GetGuid().Should().Be(run.GetProperty("id").GetGuid());
        message.GetProperty("pipelineId").GetString().Should().Be(pipelineId);
        message.GetProperty("contentSourceId").GetString().Should().Be(contentSourceId);
        message.GetProperty("status").GetString().Should().BeEquivalentTo("queued");
    }

    [Fact]
    public async Task Hub_ShouldSendARunsFirstChangeAtOnce_AndItsNextChangeWhenTheWindowCloses()
    {
        using var operatorClient = fixture.CreateClient(ScfdApiFixture.OperatorKey);
        var contentSourceId = await fixture.DeclareContentSourceAsync("feed-" + Unique() + ".example");
        var pipeline = await DataAsync(await PostAsync(operatorClient, "/api/pipelines", new { contentSourceId }));
        var pipelineId = pipeline.GetProperty("id").GetString()!;
        await fixture.Host.Services.GetRequiredService<PostgresRunChangeFeed>().Listening.WaitAsync(Within);
        var messages = Channel.CreateUnbounded<JsonElement>();
        await using var connection = Connect(ScfdApiFixture.OperatorKey);
        connection.On<JsonElement>("RunChanged", message => messages.Writer.TryWrite(message.Clone()));
        await connection.StartAsync();

        var run = await DataAsync(await PostAsync(operatorClient, "/api/runs", new { pipelineId }));
        var runId = run.GetProperty("id").GetGuid();
        // The host's clock is frozen, so no window closes: the first change must arrive without a tick.
        var first = await NextAsync(messages.Reader, runId);
        (await PostAsync(operatorClient, $"/api/runs/{runId}/cancel", new { })).Dispose();
        await Task.Delay(TimeSpan.FromMilliseconds(500));
        var early = Drain(messages.Reader, runId);
        // Advancing the clock closes the window, which sends the run's latest status.
        JsonElement? second = null;
        var elapsed = Stopwatch.StartNew();
        while (second is null && elapsed.Elapsed < Within)
        {
            fixture.Host.Clock.Advance(TimeSpan.FromSeconds(1));
            await Task.Delay(50);
            second = Drain(messages.Reader, runId);
        }

        first.GetProperty("status").GetString().Should().BeEquivalentTo("queued");
        early.Should().BeNull("a later change of the run waits for its window to close");
        second.Should().NotBeNull("the window closed");
        second!.Value.GetProperty("status").GetString().Should().BeEquivalentTo("cancelled");
    }

    [Fact]
    public async Task Hub_ShouldRefuseAClientWithNoKey_AndOneWithoutPipelinesRead()
    {
        using var operatorClient = fixture.CreateClient(ScfdApiFixture.OperatorKey);
        var tenant = await DataAsync(await PostAsync(operatorClient, "/api/tenants", new { slug = "feed-" + Unique(), name = "Feed tenant" }));
        var issued = await DataAsync(await PostAsync(operatorClient, $"/api/tenants/{tenant.GetProperty("id").GetString()}/api-keys",
            new { name = "feed-fixture", scopes = new[] { "posts:read" } }));
        await using var anonymous = Connect(null);
        await using var inTheUrl = Connect(null, ScfdApiFixture.OperatorKey);
        await using var postsOnly = Connect(issued.GetProperty("secret").GetString());

        var noKey = await Assert.ThrowsAsync<HttpRequestException>(() => anonymous.StartAsync());
        var queryKey = await Assert.ThrowsAsync<HttpRequestException>(() => inTheUrl.StartAsync());
        var wrongScope = await Assert.ThrowsAsync<HttpRequestException>(() => postsOnly.StartAsync());

        noKey.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        queryKey.StatusCode.Should().Be(HttpStatusCode.Unauthorized, "an API key in the URL query is not read");
        wrongScope.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    /// <summary>Builds a WebSocket client over the in-process host, sending <paramref name="key"/>.</summary>
    /// <param name="key">The key sent in the <c>X-Api-Key</c> header, or none.</param>
    /// <param name="urlKey">A key put in the URL query instead, to show the host does not read it.</param>
    private HubConnection Connect(string? key, string? urlKey = null)
    {
        var server = fixture.Host.Server;
        var path = urlKey is null ? ScfdHubServiceExtensions.HubPath : ScfdHubServiceExtensions.HubPath + "?access_token=" + urlKey;

        return new HubConnectionBuilder().WithUrl(new Uri(server.BaseAddress, path), options =>
        {
            options.Transports = HttpTransportType.WebSockets;
            options.HttpMessageHandlerFactory = _ => server.CreateHandler();
            if (key is not null)
                options.Headers[ApiKeyAuthenticationDefaults.HeaderName] = key;
            options.WebSocketFactory = async (context, cancellationToken) =>
            {
                var socket = server.CreateWebSocketClient();
                socket.ConfigureRequest = request =>
                {
                    foreach (var header in context.Options.Headers)
                        request.Headers[header.Key] = header.Value;
                };
                return await socket.ConnectAsync(context.Uri, cancellationToken);
            };
        }).Build();
    }

    private static async Task<JsonElement> NextAsync(ChannelReader<JsonElement> reader, Guid runId)
    {
        while (true)
        {
            var message = await reader.ReadAsync().AsTask().WaitAsync(Within);
            if (message.GetProperty("runId").GetGuid() == runId)
                return message;
        }
    }

    private static JsonElement? Drain(ChannelReader<JsonElement> reader, Guid runId)
    {
        while (reader.TryRead(out var message))
            if (message.GetProperty("runId").GetGuid() == runId)
                return message;

        return null;
    }

    private static async Task<HttpResponseMessage> PostAsync(HttpClient client, string path, object body) =>
        await client.PostAsync(path, new StringContent(JsonSerializer.Serialize(body), Encoding.UTF8, "application/json"));

    private static async Task<JsonElement> DataAsync(HttpResponseMessage response)
    {
        using (response)
        {
            var content = await response.Content.ReadAsStringAsync();

            response.IsSuccessStatusCode.Should().BeTrue(content);
            using var json = JsonDocument.Parse(content);
            return json.RootElement.GetProperty("data").Clone();
        }
    }

    private static string Unique() => Guid.NewGuid().ToString("N")[..12];
}
