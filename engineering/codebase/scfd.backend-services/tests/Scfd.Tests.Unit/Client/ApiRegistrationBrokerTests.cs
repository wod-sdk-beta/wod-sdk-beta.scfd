using System.Net;
using System.Text;
using AwesomeAssertions;
using Microsoft.Extensions.DependencyInjection;
using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Client;
using WoD.Sdk.Beta.Be.Scfd.Registration;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.Scfd.Tenants;

namespace Scfd.Tests.Unit.Client;

/// <summary>The client's mapping of service answers onto contract results; the happy path is conformance's.</summary>
public sealed class ApiRegistrationBrokerTests
{
    private const string Key = "hv_UnitTestKey000000000000000000000";

    [Theory]
    [InlineData(HttpStatusCode.BadRequest, AppErrorType.Validation)]
    [InlineData(HttpStatusCode.Unauthorized, AppErrorType.Unauthorized)]
    [InlineData(HttpStatusCode.Forbidden, AppErrorType.Forbidden)]
    [InlineData(HttpStatusCode.NotFound, AppErrorType.NotFound)]
    [InlineData(HttpStatusCode.Conflict, AppErrorType.Conflict)]
    [InlineData(HttpStatusCode.ServiceUnavailable, AppErrorType.ExternalUnavailable)]
    public async Task RegisterTenant_ShouldMapTheStatus_WhenTheServiceAnswersAProblem(HttpStatusCode status, AppErrorType expected)
    {
        var (broker, _) = Broker(new StubHandler(status, """{"title":"Problem","detail":"The service said no."}"""));

        var error = Error(await broker.RegisterTenantAsync(new TenantRegistration { Slug = "events", Name = "Events" }));

        error.Type.Should().Be(expected);
        error.Message.Should().Be("The service said no.");
    }

    [Fact]
    public async Task GetTenant_ShouldFailSerialization_WhenTheBodyIsMalformed()
    {
        var (broker, _) = Broker(new StubHandler(HttpStatusCode.OK, "{not json"));

        Error(await broker.GetTenantAsync(Guid.NewGuid())).Type.Should().Be(AppErrorType.SerializationFailed);
    }

    [Fact]
    public async Task RevokeApiKey_ShouldSendDelete_WhenAKeyIsRevoked()
    {
        var (tenantId, keyId) = (Guid.NewGuid(), Guid.NewGuid());
        var (broker, handler) = Broker(new StubHandler(HttpStatusCode.NotFound, string.Empty));

        Error(await broker.RevokeApiKeyAsync(tenantId, keyId)).Type.Should().Be(AppErrorType.NotFound);
        handler.LastRequest!.Method.Should().Be(HttpMethod.Delete);
        handler.LastRequest.RequestUri!.AbsolutePath.Should().Be($"/api/tenants/{tenantId}/api-keys/{keyId}");
    }

    [Fact]
    public async Task GetPipeline_ShouldFailAsUnavailable_WhenTheServiceIsUnreachable()
    {
        var (broker, _) = Broker(new ThrowingHandler());

        Error(await broker.GetPipelineAsync(Guid.NewGuid())).Type.Should().Be(AppErrorType.ExternalUnavailable);
    }

    [Fact]
    public async Task GetPipeline_ShouldFailAsUnavailable_WhenTheClientTimesOut()
    {
        var (broker, _) = Broker(new HangingHandler(), TimeSpan.FromMilliseconds(50));

        var error = Error(await broker.GetPipelineAsync(Guid.NewGuid()));

        error.Type.Should().Be(AppErrorType.ExternalUnavailable);
        error.Message.Should().Be("The SCFD service timed out.");
    }

    [Fact]
    public async Task GetPipeline_ShouldThrow_WhenTheCallerCancels()
    {
        var (broker, _) = Broker(new HangingHandler(), Timeout.InfiniteTimeSpan);
        using var cancellation = new CancellationTokenSource(TimeSpan.FromMilliseconds(50));

        var read = () => broker.GetPipelineAsync(Guid.NewGuid(), cancellation.Token);

        await read.Should().ThrowAsync<OperationCanceledException>();
    }

    private static (IRegistrationBroker Broker, T Handler) Broker<T>(T handler) where T : HttpMessageHandler =>
        Broker(handler, TimeSpan.FromSeconds(30));

    private static (IRegistrationBroker Broker, T Handler) Broker<T>(T handler, TimeSpan timeout) where T : HttpMessageHandler
    {
        var services = new ServiceCollection();
        services.AddScfdClient(options =>
            {
                options.BaseAddress = new Uri("http://harvest.test");
                options.ApiKey = Key;
            })
            .ConfigureHttpClient(http => http.Timeout = timeout)
            .ConfigurePrimaryHttpMessageHandler(() => handler);
        return (services.BuildServiceProvider().GetRequiredService<IRegistrationBroker>(), handler);
    }

    private static AppError Error<T>(Result<T> result) where T : notnull =>
        result.Should().BeOfType<Result<T>.Failure>().Which.Error;

    /// <summary>Answers every request with one canned response and remembers the request and its body.</summary>
    private sealed class StubHandler(HttpStatusCode status, string body) : HttpMessageHandler
    {
        public HttpRequestMessage? LastRequest { get; private set; }

        public string? LastBody { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            LastRequest = request;
            LastBody = request.Content is null ? null : await request.Content.ReadAsStringAsync(cancellationToken);

            return new HttpResponseMessage(status) { Content = new StringContent(body, Encoding.UTF8, "application/json") };
        }
    }

    /// <summary>Answers nothing until the request is cancelled.</summary>
    private sealed class HangingHandler : HttpMessageHandler
    {
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
            throw new InvalidOperationException("The delay ends only by cancellation.");
        }
    }

    /// <summary>Fails every request as a refused connection.</summary>
    private sealed class ThrowingHandler : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            throw new HttpRequestException("refused");
    }
}
