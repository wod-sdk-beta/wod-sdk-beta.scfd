using System.Net;
using System.Text.Json;
using AwesomeAssertions;
using ScfdAdapters.Tests.Unit.Integrations;
using Microsoft.Extensions.Options;
using WoD.Sdk.Beta.Be.Scfd.Steps;
using WoD.Sdk.Beta.Be.Integrations;
using WoD.Sdk.Beta.Be.Integrations.Instagram;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.ScfdAdapters.Instagram;
using WoD.Sdk.Beta.Be.Platforms.Enums;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Enums;

namespace ScfdAdapters.Tests.Unit.Instagram;

public sealed class InstagramClientTests
{
    [Fact]
    public void DescribeConfiguration_ShouldReportLocalReadinessWithoutDisclosingSettings()
    {
        var source = new ContentSourceModel
        {
            ContentPublisherId = Guid.CreateVersion7(),
            Id = Guid.NewGuid(), Key = "test_source", Name = "Test source", PlatformInstanceType = PlatformInstanceType.Instagram, Url = new Uri("https://instagram.com/"), ReadMethod = ContentSourceReadMethod.Api,
            RobotsPolicyType = RobotsPolicyType.Obey,
            RetentionClass = "standard", CapabilityPolicy = new(),
            Status = ContentSourceStatus.Active, StateSinceUtc = DateTimeOffset.UnixEpoch, CreatedAtUtc = DateTimeOffset.UnixEpoch,
        };
        InstagramOptions settings = Settings();
        var adapter = new InstagramSourceAdapter(Options.Create(settings));
        adapter.DescribeConfiguration(source).ReadinessType.Should().Be(ContentSourceReadinessType.Ready);
        JsonSerializer.Serialize(adapter.DescribeConfiguration(source)).Should().NotContain(settings.AccessToken).And.NotContain(settings.ProfessionalAccountId);
        settings.BaseAddress = "https://other.example/";
        adapter.DescribeConfiguration(source).ReadinessType.Should().Be(ContentSourceReadinessType.ConfigurationRequired);
        settings.BaseAddress = "https://graph.facebook.com/";
        settings.ProfessionalAccountId = "not-a-numeric-id";
        adapter.DescribeConfiguration(source).ReadinessType.Should().Be(ContentSourceReadinessType.ConfigurationRequired);
    }

    [Fact]
    public async Task ReadAsync_ShouldSendNoRequest_WhenConnectionIsMissingOrArgumentsAreInvalid()
    {
        var http = new StubHttpFactory();
        var settings = Settings();
        var client = Client(http, settings);
        settings.AccessToken = "";
        (await client.ReadAsync("teplofest")).OutcomeType.Should().Be(FetchOutcomeType.CapabilityUnavailable);
        settings.AccessToken = "secret-test-token";
        (await client.ReadAsync("teplofest){id}")).OutcomeType.Should().Be(FetchOutcomeType.NotApproved);
        (await client.ReadAsync("teplofest", pageSize: 0)).OutcomeType.Should().Be(FetchOutcomeType.NotApproved);
        (await client.ReadAsync("teplofest", pageSize: 51)).OutcomeType.Should().Be(FetchOutcomeType.NotApproved);
        (await client.ReadAsync("teplofest", after: "cursor){id}")).OutcomeType.Should().Be(FetchOutcomeType.UnexpectedContent);
        http.Calls.Should().BeEmpty();
    }

    [Fact]
    public async Task ReadAsync_ShouldQueryTheGivenPublisherAndPageSize_WhenNoHostAllowlistExists()
    {
        var http = new StubHttpFactory();
        http.Replies.Enqueue("""{"business_discovery":{"username":"another.publisher","media":{"data":[]}}}""");

        var result = await Client(http, Settings()).ReadAsync("another.publisher", pageSize: 7);

        result.OutcomeType.Should().Be(FetchOutcomeType.Ok);
        Uri.UnescapeDataString(http.Calls.Single().Uri.Query)
            .Should().Contain("business_discovery.username(another.publisher)").And.Contain("media.limit(7)");
    }

    [Fact]
    public async Task ReadAsync_ShouldUseHeaderCredentialsAndTheFixedOrigin_WhenFollowingAPage()
    {
        var http = new StubHttpFactory();
        http.Replies.Enqueue("""{"business_discovery":{"username":"teplofest","media":{"data":[{"id":"123"}],"paging":{"cursors":{"after":"opaqueCursor"},"next":"https://attacker.example/?access_token=must-not-follow"}}}}""");
        http.Replies.Enqueue("""{"business_discovery":{"username":"teplofest","media":{"data":[]}}}""");
        var client = Client(http, Settings());
        var first = await client.ReadAsync("teplofest");

        first.OutcomeType.Should().Be(FetchOutcomeType.Ok);
        first.After.Should().Be("opaqueCursor");
        (await client.ReadAsync("teplofest", after: first.After)).OutcomeType.Should().Be(FetchOutcomeType.Ok);
        http.Calls.Should().HaveCount(2).And.OnlyContain(call => call.Uri.Host == "graph.facebook.com" && call.Uri.Scheme == "https"
            && call.Headers["Authorization"] == "Bearer secret-test-token" && !call.Uri.AbsoluteUri.Contains("secret-test-token"));
        Uri.UnescapeDataString(http.Calls[1].Uri.Query).Should().Contain("business_discovery.username(teplofest)").And.Contain(".after(opaqueCursor)");
        first.ResourceUsage.Requests.Should().Be(1);
        first.ResourceUsage.Bytes.Should().BePositive();
        first.RequestUrl.Should().Be("https://graph.facebook.com/v1.0/123456789").And.NotContain("secret-test-token");
        first.HttpStatus.Should().Be(200);
    }

    [Theory]
    [InlineData(190, FetchOutcomeType.LoginRequired)]
    [InlineData(4, FetchOutcomeType.RateLimited)]
    [InlineData(613, FetchOutcomeType.RateLimited)]
    [InlineData(10, FetchOutcomeType.Restricted)]
    [InlineData(100, FetchOutcomeType.Restricted)]
    [InlineData(200, FetchOutcomeType.Restricted)]
    [InlineData(2, FetchOutcomeType.ProviderFailed)]
    public async Task ReadAsync_ShouldReturnAFailureOutcome_WhenPlatformReturnsAnError(int code, FetchOutcomeType expected)
    {
        var http = new StubHttpFactory { Status = HttpStatusCode.BadRequest };
        http.Replies.Enqueue(JsonSerializer.Serialize(new { error = new { code, message = "sensitive-provider-detail" } }));
        var result = await Client(http, Settings()).ReadAsync("teplofest");

        result.OutcomeType.Should().Be(expected);
        result.Message!.Should().NotContain("sensitive-provider-detail");
        if (expected == FetchOutcomeType.RateLimited) result.RetryAfter.Should().Be(TimeSpan.FromMinutes(15));
        http.Calls.Should().ContainSingle();
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("{\"cursors\":null}")]
    [InlineData("{\"cursors\":{\"after\":\"\"}}")]
    public async Task ReadAsync_ShouldReturnUnexpectedContent_WhenNextPageHasNoValidCursor(string paging)
    {
        var http = new StubHttpFactory();
        using JsonDocument fields = JsonDocument.Parse(paging);
        var values = fields.RootElement.EnumerateObject().ToDictionary(item => item.Name, item => item.Value.Clone());
        values["next"] = JsonSerializer.SerializeToElement("https://graph.facebook.com/next");
        http.Replies.Enqueue(JsonSerializer.Serialize(new { business_discovery = new { username = "teplofest", media = new { data = new[] { new { id = "123" } }, paging = values } } }));
        var result = await Client(http, Settings()).ReadAsync("teplofest");

        result.OutcomeType.Should().Be(FetchOutcomeType.UnexpectedContent);
        result.After.Should().BeNull();
        http.Calls.Should().ContainSingle();
    }

    [Theory]
    [InlineData(429, FetchOutcomeType.RateLimited)]
    [InlineData(401, FetchOutcomeType.LoginRequired)]
    [InlineData(403, FetchOutcomeType.Restricted)]
    [InlineData(302, FetchOutcomeType.InvalidRedirect)]
    public async Task ReadAsync_ShouldMapTheStatusWithoutRetrying_WhenFailureBodyIsNotJson(int status, FetchOutcomeType expected)
    {
        var http = new StubHttpFactory { Status = (HttpStatusCode)status };
        http.Replies.Enqueue("<html>Refused</html>");
        (await Client(http, Settings()).ReadAsync("teplofest"))
            .OutcomeType.Should().Be(expected);
        http.Calls.Should().ContainSingle();
    }

    [Fact]
    public async Task ReadAsync_ShouldFailExplicitly_WhenResponseIsOversizedOrNamesAnotherPublisher()
    {
        var http = new StubHttpFactory();
        var settings = Settings();
        http.Replies.Enqueue(new string('x', 2048));
        var client = Client(http, settings, new() { BaseAddress = new Uri(settings.BaseAddress), MaximumResponseBytes = 1024 });
        (await client.ReadAsync("teplofest")).OutcomeType.Should().Be(FetchOutcomeType.ResponseTooLarge);
        http.Replies.Enqueue("""{"business_discovery":{"username":"other","media":{"data":[]}}}""");
        var wrongPublisher = await client.ReadAsync("teplofest");

        wrongPublisher.OutcomeType.Should().Be(FetchOutcomeType.UnexpectedContent);
        wrongPublisher.Media.Should().BeEmpty();
        wrongPublisher.After.Should().BeNull();
    }

    [Fact]
    public async Task ReadAsync_ShouldDistinguishTimeoutFromCancellation()
    {
        var http = new StubHttpFactory { BeforeReply = token => Task.Delay(Timeout.Infinite, token) };
        var settings = Settings();
        var client = Client(http, settings, new() { BaseAddress = new Uri(settings.BaseAddress), Timeout = TimeSpan.FromMilliseconds(10) });
        (await client.ReadAsync("teplofest")).OutcomeType.Should().Be(FetchOutcomeType.FetchTimeout);
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => client.ReadAsync("teplofest", cancellationToken: cancellation.Token));
    }

    private static InstagramMediaBroker Client(
        StubHttpFactory http,
        InstagramOptions settings,
        InstagramIntegrationOptions? transport = null)
    {
        return new(
            new InstagramClient(http.CreateClient("fixture"), new TokenService(settings),
                transport ?? new() { BaseAddress = new Uri(settings.BaseAddress) }, TimeProvider.System), Options.Create(settings));
    }

    private sealed class TokenService(InstagramOptions settings) : IAccessTokenService
    {
        public Task<string?> GetAccessTokenAsync(CancellationToken ct = default)
        {
            return Task.FromResult<string?>(settings.AccessToken);
        }
    }

    internal static InstagramOptions Settings()
    {
        return new()
        {
            AccessToken = "secret-test-token", ProfessionalAccountId = "123456789", ApiVersion = "v1.0",
        };
    }
}
