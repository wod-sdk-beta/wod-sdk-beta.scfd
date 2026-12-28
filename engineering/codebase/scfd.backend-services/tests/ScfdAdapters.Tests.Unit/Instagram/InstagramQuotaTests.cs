using System.Diagnostics.Metrics;
using System.Net;
using AwesomeAssertions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Testing;
using WoD.Sdk.Beta.Be.ScfdAdapters.Instagram;

namespace ScfdAdapters.Tests.Unit.Instagram;

public sealed class InstagramQuotaTests
{
    [Fact]
    public async Task Quota_ShouldMeasureEveryAnswerAndLogOnlyACrossing_WhenTheUsageCrossesThePause()
    {
        var replies = new UsageReplies(11, 85, 92, 33);
        var logs = new FakeLogCollector();
        var measured = new List<int>();
        using var listener = new MeterListener();
        listener.InstrumentPublished = (instrument, meters) =>
        {
            if (instrument.Name == "scfd.instagram.quota.usage")
                meters.EnableMeasurementEvents(instrument);
        };
        listener.SetMeasurementEventCallback<int>((_, value, tags, _) =>
        {
            if (tags.ToArray().Any(tag => tag.Value is "call_count"))
                measured.Add(value);
        });
        listener.Start();

        var services = new ServiceCollection().AddLogging(logging => logging.AddProvider(new FakeLoggerProvider(logs)));
        services.AddScfdInstagram().Configure(options =>
        {
            options.AccessToken = "synthetic-instagram-token";
            options.ProfessionalAccountId = "123456789";
            options.ApiVersion = "v1.0";
        });
        services.AddHttpClient("WoD.Integrations.Instagram").ConfigurePrimaryHttpMessageHandler(() => replies);
        await using var provider = services.BuildServiceProvider();
        var broker = provider.GetRequiredService<IInstagramMediaBroker>();

        for (int call = 0; call < 4; call++)
            await broker.ReadAsync("approved");

        measured.Should().Equal(11, 85, 92, 33);
        logs.GetSnapshot().Where(record => record.Category?.EndsWith("InstagramQuotaHandler", StringComparison.Ordinal) == true)
            .Select(record => (record.Id.Id, record.Level, record.GetStructuredStateValue("UsagePercent")))
            .Should().Equal((5102, LogLevel.Warning, "85"), (5103, LogLevel.Information, "33"));
    }

    private sealed class UsageReplies(params int[] percents) : HttpMessageHandler
    {
        private int _calls;

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var response = new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("""{"business_discovery":{"username":"approved","media":{"data":[]}}}"""),
            };
            response.Headers.Add("X-App-Usage", $$"""{"call_count":{{percents[_calls++]}},"total_cputime":1,"total_time":2}""");

            return Task.FromResult(response);
        }
    }
}
