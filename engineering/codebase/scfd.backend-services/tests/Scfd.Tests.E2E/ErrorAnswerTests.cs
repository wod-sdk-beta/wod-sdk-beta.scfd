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
using WoD.Sdk.Beta.Be.Web.ExceptionHandling;
using RealEstateProgram = Scfd.RealEstate.Api.Program;

namespace Scfd.Tests.E2E;

/// <summary>A refused request answers its key and the caller's language, whichever part of the host refused it.</summary>
[Collection(ScfdApiCollection.Name)]
public sealed class ErrorAnswerTests(ScfdApiFixture fixture)
{
    private static readonly string Unknown = Guid.NewGuid().ToString();

    [Theory]
    [InlineData("ru", "ru")]
    [InlineData("ru-RU", "ru")]
    [InlineData("uz", "uz")]
    [InlineData("uz-Cyrl", "uz")]
    [InlineData("de, uz;q=0.5, ru;q=0.7", "ru")]
    [InlineData("en-US, ru;q=0.5", null)]
    [InlineData("de", null)]
    [InlineData("not a language;;", null)]
    [InlineData(null, null)]
    public async Task Error_ShouldAnswerTheCallersLanguageAndItsKey_WhenThePipelineIsUnknown(string? acceptLanguage, string? expected)
    {
        using var client = fixture.CreateClient(ScfdApiFixture.OperatorKey);
        var text = RegistrationErrorTexts.PipelineNotFound;

        var problem = await ProblemAsync(client, HttpMethod.Get, "/api/pipelines/" + Unknown, HttpStatusCode.NotFound, acceptLanguage);

        problem.GetProperty("detail").GetString().Should().Be(In(text, expected).Replace("{pipelineId}", Unknown));
        problem.GetProperty("messageKey").GetString().Should().Be(text.Key);
        problem.GetProperty("params").GetProperty("pipelineId").GetString().Should().Be(Unknown, "an argument does not follow the reader");
    }

    [Fact]
    public async Task Error_ShouldAddOnlyTheKeyAndTheArgumentsToTheBody_WhenItIsEnglish()
    {
        using var client = fixture.CreateClient(ScfdApiFixture.OperatorKey);

        var problem = await ProblemAsync(client, HttpMethod.Get, "/api/pipelines/" + Unknown, HttpStatusCode.NotFound, null);

        problem.EnumerateObject().Select(property => property.Name)
            .Should().BeEquivalentTo("type", "title", "status", "detail", "instance", "code", "traceId", "requestId", "messageKey", "params");
        problem.GetProperty("params").GetRawText().Should().Be($$"""{"pipelineId":"{{Unknown}}"}""");
        problem.GetProperty("code").GetString().Should().Be(nameof(AppErrorType.NotFound));
        problem.GetProperty("detail").GetString().Should().Be($"No pipeline has the id {Unknown}.");
    }

    [Fact]
    public async Task Error_ShouldSpellItsArgumentsAsItsTextDoes_WhenTheyAreAValidatorsOperands()
    {
        using var client = fixture.CreateClient(ScfdApiFixture.OperatorKey);

        var problem = await ProblemAsync(client, HttpMethod.Get, "/api/runs?limit=0", HttpStatusCode.BadRequest, "ru");

        problem.GetProperty("messageKey").GetString().Should().Be(RequestLimitErrorTexts.OutOfRange.Key);
        problem.GetProperty("params").GetRawText().Should().Be($$"""{"From":1,"To":{{RunListConstants.MaxLimit}}}""");
    }

    [Theory]
    [InlineData("ru", "Требуется вход в систему.")]
    [InlineData(null, "An API key is required; send it as a Bearer token or in the key header.")]
    public async Task Error_ShouldAnswerTheSdksText_WhenTheCallerSendsNoKey(string? acceptLanguage, string expected)
    {
        using var client = fixture.CreateClient();

        var problem = await ProblemAsync(client, HttpMethod.Get, "/api/pipelines/" + Unknown, HttpStatusCode.Unauthorized, acceptLanguage);

        problem.GetProperty("detail").GetString().Should().Be(expected);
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
        var text = code == RequestErrorTexts.ValueMissing.Key ? RequestErrorTexts.ValueMissing : RequestErrorTexts.ValueInvalid;

        foreach (var language in new[] { "ru", "uz", null })
        {
            var problem = await ProblemAsync(client, new HttpMethod(method), path, HttpStatusCode.BadRequest, language, body);

            problem.GetProperty("code").GetString().Should().Be(nameof(AppErrorType.Validation));
            var error = problem.GetProperty("errors").EnumerateArray().Should().ContainSingle().Subject;
            error.GetProperty("property").GetString().Should().Be(field);
            error.GetProperty("code").GetString().Should().Be(code);
            // English keeps the framework's own sentence, which says more than the text does.
            var message = error.GetProperty("message").GetString();
            if (language is null)
                message.Should().NotBeNullOrWhiteSpace();
            else
                message.Should().Be(In(text, language));
        }
    }

    [Fact]
    public async Task Configuration_ShouldHaveTheLastWord_WhenItOverridesATextOrTurnsTranslationOff()
    {
        var connection = fixture.Host.Services.GetRequiredService<IConfiguration>()["DatabaseSettings:ConnectionString"]!;
        await using var overridden = ScfdApiFixture.CreateHost(connection,
            new Dictionary<string, string?> { ["Validation:Translation:Messages:ru:" + RunErrorTexts.NotFound.Key] = "Нет такого запуска." });
        await using var disabled = ScfdApiFixture.CreateHost(connection, new Dictionary<string, string?> { ["Validation:Translation:Enabled"] = "false" });

        (await RunDetailAsync(overridden)).Should().Be("Нет такого запуска.");
        (await RunDetailAsync(disabled)).Should().Be(RunErrorTexts.NotFound.Text);

        static async Task<string?> RunDetailAsync(WebApiTestHost<Program> host)
        {
            using var client = host.CreateClient();
            client.DefaultRequestHeaders.Add("X-Api-Key", ScfdApiFixture.OperatorKey);
            return (await ProblemAsync(client, HttpMethod.Get, "/api/runs/" + Unknown, HttpStatusCode.NotFound, "ru")).GetProperty("detail").GetString();
        }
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

        foreach (var language in new[] { "ru", "uz", null })
        {
            var problem = await ProblemAsync(client, HttpMethod.Get, "/api/apartments/search?dateFilter.type=postDate&dateFilter.type=postDate",
                HttpStatusCode.BadRequest, language);

            var error = problem.GetProperty("errors").EnumerateArray().Should().ContainSingle().Subject;
            error.GetProperty("property").GetString().Should().Be("dateFilter");
            error.GetProperty("code").GetString().Should().Be(PostSearchErrorTexts.DateFilterRepeated.Key);
            error.GetProperty("message").GetString().Should().Be(In(PostSearchErrorTexts.DateFilterRepeated, language));
        }
    }

    private static string In(ErrorText text, string? language) => language is null ? text.Text : text.Translations[language];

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
        string? acceptLanguage,
        string? body = null)
    {
        using var request = new HttpRequestMessage(method, path);
        if (acceptLanguage is not null)
            request.Headers.TryAddWithoutValidation("Accept-Language", acceptLanguage).Should().BeTrue();
        if (body is not null)
            request.Content = new StringContent(body, Encoding.UTF8, "application/json");

        using var response = await client.SendAsync(request);

        response.StatusCode.Should().Be(status);
        (response.Content.Headers.ContentType?.MediaType).Should().Be("application/problem+json");
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return document.RootElement.Clone();
    }
}
