using System.Net;
using System.Text;
using AwesomeAssertions;
using Microsoft.Extensions.DependencyInjection;
using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Client;
using WoD.Sdk.Beta.Be.Scfd.Client.Runs;
using WoD.Sdk.Beta.Be.Scfd.Runs;

namespace Scfd.Tests.Unit.Client;

/// <summary>How the clients read the service's problem responses.</summary>
public sealed class ScfdDataHttpTests
{
    [Fact]
    public async Task Problem_ShouldKeepItsMessageKey_WhenTheServiceSendsOne()
    {
        var body = """{"title":"Validation","detail":"The page token is not valid.","messageKey":"PageTokenInvalid"}""";

        var error = await ErrorAsync(HttpStatusCode.BadRequest, "application/problem+json", body);

        error.Type.Should().Be(AppErrorType.Validation);
        error.Metadata.Should().BeEquivalentTo(RunErrors.PageTokenInvalid().Metadata, "the client's error reads like the in-process one");
    }

    [Theory]
    [InlineData("text/plain; charset=nonsense", "bad gateway")]
    [InlineData("application/problem+json; charset=nonsense", """{"detail":"bad gateway"}""")]
    public async Task ErrorBody_ShouldBeAFailureResult_WhenItsCharsetIsUnknown(string contentType, string body)
    {
        var error = await ErrorAsync(HttpStatusCode.BadGateway, contentType, body);

        error.Type.Should().Be(AppErrorType.ExternalUnavailable);
        error.Message.Should().Be("The SCFD service answered 502.");
    }

    /// <summary>Returns the error a run read gets from one canned answer.</summary>
    private static async Task<AppError> ErrorAsync(HttpStatusCode status, string contentType, string body)
    {
        var services = new ServiceCollection().AddLogging();
        services.AddScfdClient(options => options.BaseAddress = new Uri("https://scfd.test"));
        services.AddScfdRunClient();
        services.AddHttpClient<IRunBroker, ApiRunBroker>()
            .ConfigurePrimaryHttpMessageHandler(() => new CannedHandler(status, contentType, body));
        await using var provider = services.BuildServiceProvider();

        var result = await provider.GetRequiredService<IRunBroker>().GetAsync(Guid.NewGuid());

        return result.Should().BeOfType<Result<RunModel>.Failure>().Which.Error;
    }

    private sealed class CannedHandler(HttpStatusCode status, string contentType, string body) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var content = new ByteArrayContent(Encoding.UTF8.GetBytes(body));
            content.Headers.TryAddWithoutValidation("Content-Type", contentType);

            return Task.FromResult(new HttpResponseMessage(status) { Content = content });
        }
    }
}
