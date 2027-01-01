using System.Net;
using System.Text;
using System.Text.Json;
using AwesomeAssertions;
using Microsoft.Extensions.DependencyInjection;
using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Foundation.Validation;
using WoD.Sdk.Beta.Be.Scfd.Client;
using WoD.Sdk.Beta.Be.Scfd.Client.Runs;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;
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
        error.MessageKey().Should().Be(RunErrorTexts.PageTokenInvalid.Key);
    }

    /// <summary>A host that got an error from the service answers its own caller as the service would have.</summary>
    [Fact]
    public async Task Problem_ShouldKeepItsKeyAndArguments_WhenAHostForwardsIt()
    {
        var limit = new ErrorText("tests.limit", "At most {max} runs of {kind} for '{name}'.");
        var original = limit.ToError(AppErrorType.Conflict, [("max", 21), ("kind", WorkTypeTexts.Capture), ("name", "{max}")]);
        var extensions = (IReadOnlyDictionary<string, object?>)original.Metadata![ErrorText.ProblemExtensionsMetadata]!;
        var body = JsonSerializer.Serialize(new Dictionary<string, object?>(extensions) { ["detail"] = original.Message });

        var forwarded = await ErrorAsync(HttpStatusCode.Conflict, "application/problem+json", body);

        (forwarded.Type, forwarded.Message, forwarded.MessageKey()).Should().Be((original.Type, original.Message, original.MessageKey()));
        JsonSerializer.Serialize(forwarded.Metadata![ErrorText.ProblemExtensionsMetadata]).Should().Be(JsonSerializer.Serialize(extensions),
            "the host's own problem body repeats the key and the arguments");
    }

    [Fact]
    public async Task FieldErrors_ShouldGiveTheirOperandsBack_WhenTheServiceRefusesARequest()
    {
        var body = $$$"""
            {"detail":"No.","errors":[
              {"property":"schedules[0]","code":"schedules.repeated","message":"No.","params":{"Kind":"{{{WorkTypeTexts.Capture.Key}}}","Max":3,"Name":"x"}},
              {"property":"name","code":"NotEmptyValidator","message":"No."}]}
            """;

        var error = await ErrorAsync(HttpStatusCode.BadRequest, "application/problem+json", body);

        var failures = error.Should().BeOfType<ValidationError>().Which.Failures;
        failures[0].Params.Should().BeEquivalentTo(new Dictionary<string, object> { ["Kind"] = WorkTypeTexts.Capture, ["Max"] = 3L, ["Name"] = "x" });
        failures[1].Params.Should().BeNull();
    }

    [Theory]
    [InlineData("""{"detail":"No.","messageKey":"runs.not_found","params":5}""")]
    [InlineData("""{"detail":"No.","messageKey":"runs.not_found","params":{"wwwAuthenticate":"Basic"}}""")]
    [InlineData("""{"detail":"No.","messageKey":"runs.not_found"}""")]
    public async Task Problem_ShouldKeepItsKeyAlone_WhenItsArgumentsDoNotRead(string body)
    {
        var error = await ErrorAsync(HttpStatusCode.NotFound, "application/problem+json", body);

        (error.Type, error.Message, error.MessageKey()).Should().Be((AppErrorType.NotFound, "No.", "runs.not_found"));
        error.Metadata!.Keys.Should().BeEquivalentTo(ErrorText.KeyMetadata, ErrorText.ProblemExtensionsMetadata);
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
    private static async Task<AppError> ErrorAsync(
        HttpStatusCode status,
        string contentType,
        string body)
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

    private sealed class CannedHandler(
        HttpStatusCode status,
        string contentType,
        string body) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var content = new ByteArrayContent(Encoding.UTF8.GetBytes(body));
            content.Headers.TryAddWithoutValidation("Content-Type", contentType);

            return Task.FromResult(new HttpResponseMessage(status) { Content = content });
        }
    }
}
