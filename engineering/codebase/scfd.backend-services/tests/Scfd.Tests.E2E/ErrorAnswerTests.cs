using System.Net;
using System.Text;
using System.Text.Json;
using AwesomeAssertions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using WoD.Sdk.Beta.Be.Files.Testing.Fakes;
using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Scfd.Errors;
using WoD.Sdk.Beta.Be.Scfd.Registration;
using WoD.Sdk.Beta.Be.Scfd.Runs;
using WoD.Sdk.Beta.Be.Scfd.Search;
using WoD.Sdk.Beta.Be.Testing;
using RealEstateProgram = Scfd.RealEstate.Api.Program;

namespace Scfd.Tests.E2E;

/// <summary>A refused request answers its key and its arguments, whichever part of the host refused it.</summary>
[Collection(ScfdApiCollection.Name)]
public sealed class ErrorAnswerTests(ScfdApiFixture fixture)
{
    private static readonly string Unknown = Guid.NewGuid().ToString();

    [Fact]
    public async Task Error_ShouldAddOnlyTheKeyAndTheArgumentsToTheBody_WhenThePipelineIsUnknown()
    {
        using var client = fixture.CreateClient(ScfdApiFixture.OperatorKey);

        var problem = await ProblemAsync(client, HttpMethod.Get, "/api/pipelines/" + Unknown, HttpStatusCode.NotFound);

        problem.EnumerateObject().Select(property => property.Name)
            .Should().BeEquivalentTo("type", "title", "status", "detail", "instance", "code", "traceId", "requestId", "messageKey", "params");
        problem.GetProperty("messageKey").GetString().Should().Be(RegistrationErrorTexts.PipelineNotFound.Key);
        problem.GetProperty("params").GetRawText().Should().Be($$"""{"pipelineId":"{{Unknown}}"}""");
        problem.GetProperty("code").GetString().Should().Be(nameof(AppErrorType.NotFound));
        problem.GetProperty("detail").GetString().Should().Be($"No pipeline has the id {Unknown}.");
    }

    [Fact]
    public async Task Error_ShouldSpellItsArgumentsAsItsTextDoes_WhenTheyAreAValidatorsOperands()
    {
        using var client = fixture.CreateClient(ScfdApiFixture.OperatorKey);

        var problem = await ProblemAsync(client, HttpMethod.Get, "/api/runs?limit=0", HttpStatusCode.BadRequest);

        problem.GetProperty("messageKey").GetString().Should().Be(RequestLimitErrorTexts.OutOfRange.Key);
        problem.GetProperty("params").GetRawText().Should().Be($$"""{"From":1,"To":{{RunListConstants.MaxLimit}}}""");
    }

    [Fact]
    public async Task Error_ShouldAnswerTheSdksText_WhenTheCallerSendsNoKey()
    {
        using var client = fixture.CreateClient();

        var problem = await ProblemAsync(client, HttpMethod.Get, "/api/pipelines/" + Unknown, HttpStatusCode.Unauthorized);

        problem.GetProperty("detail").GetString().Should().Be("An API key is required; send it as a Bearer token or in the key header.");
    }

    [Theory]
    [InlineData("GET", "/api/runs?limit=abc", null, "limit", "request.value_invalid")]
    [InlineData("POST", "/api/tenants", """{"slug":5,"name":"x"}""", "slug", "request.value_invalid")]
    [InlineData("POST", "/api/pipelines", """{"contentSourceId":"5d1c5f0e-4e0a-4d0e-9a55-0d6b6a1c7c11","schedules":[{"type":"zz"}]}""", "schedules[0].type", "request.value_invalid")]
    [InlineData("POST", "/api/tenants", "{", "", "request.value_invalid")]
    [InlineData("POST", "/api/tenants", "", "", "request.value_missing")]
    public async Task Binding_ShouldAnswerFieldCodeAndMessage_WhenTheRequestCannotBeRead(
        string method,
        string path,
        string? body,
        string field,
        string code)
    {
        using var client = fixture.CreateClient(ScfdApiFixture.OperatorKey);

        var problem = await ProblemAsync(client, new HttpMethod(method), path, HttpStatusCode.BadRequest, body);

        problem.GetProperty("code").GetString().Should().Be(nameof(AppErrorType.Validation));
        var error = problem.GetProperty("errors").EnumerateArray().Should().ContainSingle().Subject;
        error.GetProperty("property").GetString().Should().Be(field);
        error.GetProperty("code").GetString().Should().Be(code);
        // The framework's own sentence stays, which says more than the text does.
        error.GetProperty("message").GetString().Should().NotBeNullOrWhiteSpace();
    }

    [Fact]
    public async Task Validator_ShouldAnswerItsRulesText_WhenTheRealEstateSearchRepeatsADateField()
    {
        using var operators = fixture.CreateClient(ScfdApiFixture.OperatorKey);
        var tenant = await CreatedIdAsync(operators, "/api/tenants", new { slug = "texts-" + Guid.NewGuid().ToString("N")[..8], name = "Text reader" }, "id");
        var secret = await CreatedIdAsync(operators, $"/api/tenants/{tenant}/api-keys", new { name = "text-reader", scopes = new[] { "posts:read" } }, "secret");
        await using var realEstate = new WebApiTestHost<RealEstateProgram>
        {
            ConfigureConfigurationHook = configuration => configuration.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["DatabaseSettings:ConnectionString"] = fixture.Host.Services.GetRequiredService<IConfiguration>()["DatabaseSettings:ConnectionString"],
                ["Scfd:Operator:ApiKey"] = ScfdApiFixture.OperatorKey,
                ["AllowedHosts"] = "localhost",
                ["Logging:LogLevel:Default"] = "Warning",
            }),
            ConfigureServicesHook = services => services.AddFakeFiles(),
        };
        using var client = realEstate.CreateClient();
        client.DefaultRequestHeaders.Add("X-Api-Key", secret);

        var problem = await ProblemAsync(client, HttpMethod.Get, "/api/apartments/search?dateFilter.type=postDate&dateFilter.type=postDate",
            HttpStatusCode.BadRequest);

        var error = problem.GetProperty("errors").EnumerateArray().Should().ContainSingle().Subject;
        error.GetProperty("property").GetString().Should().Be("dateFilter");
        error.GetProperty("code").GetString().Should().Be(PostSearchErrorTexts.DateFilterRepeated.Key);
        error.GetProperty("message").GetString().Should().Be(PostSearchErrorTexts.DateFilterRepeated.Text);
    }

    private static async Task<string> CreatedIdAsync(
        HttpClient client,
        string path,
        object body,
        string property)
    {
        using var response = await client.PostAsync(path, new StringContent(JsonSerializer.Serialize(body), Encoding.UTF8, "application/json"));
        return (await Shared.ApiResponses.DataAsync(response)).GetProperty(property).GetString()!;
    }

    private static async Task<JsonElement> ProblemAsync(
        HttpClient client,
        HttpMethod method,
        string path,
        HttpStatusCode status,
        string? body = null)
    {
        using var request = new HttpRequestMessage(method, path);
        if (body is not null)
            request.Content = new StringContent(body, Encoding.UTF8, "application/json");

        using var response = await client.SendAsync(request);

        response.StatusCode.Should().Be(status);
        (response.Content.Headers.ContentType?.MediaType).Should().Be("application/problem+json");
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return document.RootElement.Clone();
    }
}
