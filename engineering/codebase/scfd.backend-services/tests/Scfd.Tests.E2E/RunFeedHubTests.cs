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
using static Scfd.Tests.Shared.ApiResponses;

namespace Scfd.Tests.E2E;

/// <summary>Checks the SCFD hub through the real API: both transports, the key gate and the run hint.</summary>
[Collection(ScfdApiCollection.Name)]
public sealed class RunFeedHubTests(ScfdApiFixture fixture)
{
    private static readonly TimeSpan Within = TimeSpan.FromSeconds(10);

    [Theory]
    [InlineData("Scfd:RunFeed:ReconnectDelay", "00:00:00")]
    [InlineData("Scfd:RunFeed:SubscriberCapacity", "0")]
    public async Task Startup_ShouldRefuse_WhenARunFeedSettingIsInvalid(string key, string value)
    {
        await using var database = await ScfdTestDatabase.CreateMigratedAsync("run_feed_settings");
        await using var host = ScfdApiFixture.CreateHost(database, new Dictionary<string, string?> { [key] = value });

        Action start = () => host.CreateClient().Dispose();

        start.Should().Throw<OptionsValidationException>("a host that answers healthy and then stops passes a rollout check");
    }

    [Theory]
    [InlineData(HttpTransportType.WebSockets, false)]
    [InlineData(HttpTransportType.LongPolling, false)]
    [InlineData(HttpTransportType.WebSockets, true)]
    [InlineData(HttpTransportType.LongPolling, true)]
    public async Task Hub_ShouldPushRunChanged_ToAKeyedClient_ForARunItStarts(HttpTransportType transport, bool isTenantKey)
    {
        using var operatorClient = fixture.CreateClient(ScfdApiFixture.OperatorKey);
        var contentSourceId = await fixture.DeclareContentSourceAsync("feed-" + Unique() + ".example");
        var pipeline = await DataAsync(await PostAsync(operatorClient, "/api/pipelines", new { contentSourceId }));
        var pipelineId = pipeline.GetProperty("id").GetString()!;
        // A run queued before the listener holds its LISTEN would announce nothing.
        await fixture.Host.Services.GetRequiredService<PostgresRunChangeFeed>().Listening.WaitAsync(Within);
        var received = new TaskCompletionSource<JsonElement>(TaskCreationOptions.RunContinuationsAsynchronously);
        // Every connection that may read runs receives every run, so a tenant's key sees the operator's.
        var key = isTenantKey ? await TenantKeyAsync(operatorClient, "pipelines:read") : ScfdApiFixture.OperatorKey;
        await using var connection = Connect(transport, key, null);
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
        await using var connection = Connect(HttpTransportType.WebSockets, ScfdApiFixture.OperatorKey, null);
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

    [Theory]
    [InlineData(HttpTransportType.WebSockets)]
    [InlineData(HttpTransportType.LongPolling)]
    public async Task Hub_ShouldRefuseAClientWithNoKeyOrAWrongOne_AndOneWithoutPipelinesRead(HttpTransportType transport)
    {
        using var operatorClient = fixture.CreateClient(ScfdApiFixture.OperatorKey);
        await using var anonymous = Connect(transport, null, null);
        await using var unknown = Connect(transport, "hv_NotAnIssuedKey000000000000000000", null);
        await using var inTheUrl = Connect(transport, null, ScfdApiFixture.OperatorKey);
        await using var postsOnly = Connect(transport, await TenantKeyAsync(operatorClient, "posts:read"), null);

        var noKey = await Assert.ThrowsAsync<HttpRequestException>(() => anonymous.StartAsync());
        var wrongKey = await Assert.ThrowsAsync<HttpRequestException>(() => unknown.StartAsync());
        var queryKey = await Assert.ThrowsAsync<HttpRequestException>(() => inTheUrl.StartAsync());
        var wrongScope = await Assert.ThrowsAsync<HttpRequestException>(() => postsOnly.StartAsync());

        noKey.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        wrongKey.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        queryKey.StatusCode.Should().Be(HttpStatusCode.Unauthorized, "an API key in the URL query is not read");
        wrongScope.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    /// <summary>Issues a key with <paramref name="scope"/> to a new tenant and returns its secret.</summary>
    private static async Task<string> TenantKeyAsync(HttpClient operatorClient, string scope)
    {
        var tenant = await DataAsync(await PostAsync(operatorClient, "/api/tenants", new { slug = "feed-" + Unique(), name = "Feed tenant" }));
        var issued = await DataAsync(await PostAsync(operatorClient, $"/api/tenants/{tenant.GetProperty("id").GetString()}/api-keys",
            new { name = "feed-fixture", scopes = new[] { scope } }));

        return issued.GetProperty("secret").GetString()!;
    }

    /// <summary>Builds a client of one transport over the in-process host, sending <paramref name="key"/>.</summary>
    /// <param name="transport">The transport: a WebSocket, or long polling as a console with a key uses.</param>
    /// <param name="key">The key sent in the <c>X-Api-Key</c> header, or none.</param>
    /// <param name="urlKey">A key put in the URL query instead, to show the host does not read it.</param>
    private HubConnection Connect(
        HttpTransportType transport,
        string? key,
        string? urlKey)
    {
        var server = fixture.Host.Server;
        var path = urlKey is null ? ScfdHubServiceExtensions.HubPath : ScfdHubServiceExtensions.HubPath + "?access_token=" + urlKey;

        return new HubConnectionBuilder().WithUrl(new Uri(server.BaseAddress, path), options =>
        {
            options.Transports = transport;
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

    private static async Task<HttpResponseMessage> PostAsync(
        HttpClient client,
        string path,
        object body)
    {
        return await client.PostAsync(path, new StringContent(JsonSerializer.Serialize(body), Encoding.UTF8, "application/json"));
    }

    private static string Unique()
    {
        return Guid.NewGuid().ToString("N")[..12];
    }
}
