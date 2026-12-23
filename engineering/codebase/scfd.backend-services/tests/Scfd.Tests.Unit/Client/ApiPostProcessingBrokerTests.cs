using System.Net;
using System.Text;
using AwesomeAssertions;
using Microsoft.Extensions.DependencyInjection;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Client;
using WoD.Sdk.Beta.Be.Scfd.Client.Delivery;
using WoD.Sdk.Beta.Be.Scfd.Posts;
using WoD.Sdk.Beta.Be.Scfd.Runs;

namespace Scfd.Tests.Unit.Client;

/// <summary>The processing evidence client's route and answer mapping, over a canned service.</summary>
public sealed class ApiPostProcessingBrokerTests
{
    [Fact]
    public async Task ListAsync_ShouldAskForThePostAndReadItsResults_WithOrWithoutASource()
    {
        var post = Guid.NewGuid();
        var source = Guid.NewGuid();
        var handler = new StubHandler($$"""
            {"data":[{"captureId":"{{Guid.NewGuid()}}","contentSourceId":"{{source}}","linkId":"{{Guid.NewGuid()}}",
              "runId":"{{Guid.NewGuid()}}","processor":"event@1","isCurrent":true,"runStatus":"completed","output":{"title":"Fair"}
            }]}
            """);
        var services = new ServiceCollection();
        services.AddScfdClient(options =>
        {
            options.BaseAddress = new Uri("http://harvest.test");
            options.ApiKey = "hv_UnitTestKey000000000000000000000";
        });
        services.AddScfdDataClient();
        services.ConfigureHttpClientDefaults(builder => builder.ConfigurePrimaryHttpMessageHandler(() => handler));
        await using var provider = services.BuildServiceProvider();
        var broker = provider.GetRequiredService<IPostProcessingBroker>();

        var result = await broker.ListAsync(post);

        handler.Paths[^1].Should().Be($"/api/posts/{post}/processing?limit=50");
        var row = result.ValueOrThrow().Should().ContainSingle().Which;
        (row.ContentSourceId, row.Processor, row.IsCurrent, row.RunStatus).Should().Be((source, "event@1", true, RunStatus.Completed));
        row.Output!.Value.GetProperty("title").GetString().Should().Be("Fair");

        await broker.ListAsync(post, 5, source);

        handler.Paths[^1].Should().Be($"/api/posts/{post}/processing?limit=5&contentSourceId={source}");
    }

    /// <summary>Answers every request with one canned body and remembers each path.</summary>
    private sealed class StubHandler(string body) : HttpMessageHandler
    {
        public List<string> Paths { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Paths.Add(request.RequestUri!.PathAndQuery);
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(body, Encoding.UTF8, "application/json") });
        }
    }
}
