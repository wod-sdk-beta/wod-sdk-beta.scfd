using System.Text.Json;
using AwesomeAssertions;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using WoD.Sdk.Beta.Be.Foundation.Localization;
using WoD.Sdk.Beta.Be.Foundation.Validation;
using WoD.Sdk.Beta.Be.Web.Localization;

namespace Be.Data.Tests.Unit;

/// <summary>Pins the reader's language of an answer: its texts, and the headers a cache tells answers apart by.</summary>
public sealed class ReaderLanguageTests
{
    private static readonly LocalizedText Tea = new("Tea", new Dictionary<string, string> { ["ru"] = "Чай", ["uz"] = "Choy" });

    [Theory]
    [InlineData("ru", "Чай")]
    [InlineData("uz-Cyrl", "Choy")]
    [InlineData("de", "Tea")]
    [InlineData(null, "Tea")]
    public void ControllerJson_ShouldHoldTheReadersText_WhenARequestIsServed(string? acceptLanguage, string expected)
    {
        using var services = Services();
        var options = services.GetRequiredService<IOptions<JsonOptions>>().Value.JsonSerializerOptions;
        services.GetRequiredService<IHttpContextAccessor>().HttpContext = Request(services, acceptLanguage);

        JsonSerializer.Deserialize<string>(JsonSerializer.Serialize(Tea, options)).Should().Be(expected);
    }

    [Fact]
    public void ControllerJson_ShouldHoldTheDefaultText_WhenNoRequestIsServed()
    {
        using var services = Services();
        services.GetRequiredService<IHttpContextAccessor>().HttpContext = null;

        JsonSerializer.Serialize(Tea, services.GetRequiredService<IOptions<JsonOptions>>().Value.JsonSerializerOptions).Should().Be("\"Tea\"");
    }

    [Theory]
    [InlineData("ru-RU", 200, "application/json; charset=utf-8", "ru")]
    [InlineData("uz-Cyrl", 200, "application/json", "uz")]
    [InlineData("de, ru;q=0.4", 200, "application/json", "ru")]
    [InlineData("de", 200, "application/json", "en")]
    [InlineData(null, 404, "application/problem+json", "en")]
    [InlineData("ru", 304, null, "ru")]
    public async Task Answer_ShouldNameItsLanguageAndVary_WhenItIsJsonOrNotModified(
        string? acceptLanguage,
        int status,
        string? contentType,
        string expected)
    {
        var headers = await AnswerAsync(acceptLanguage, status, contentType);

        headers.ContentLanguage.ToString().Should().Be(expected);
        headers.Vary.ToString().Should().Be("Accept-Language");
    }

    [Theory]
    [InlineData("image/png", true)]
    [InlineData(null, true)]
    [InlineData("application/json", false)]
    public async Task Answer_ShouldStayUnmarked_WhenItHoldsNoTextsOrTranslationIsOff(string? contentType, bool isEnabled)
    {
        var headers = await AnswerAsync("ru", 200, contentType, isEnabled);

        headers.ContentLanguage.Should().BeEmpty();
        headers.Vary.Should().BeEmpty();
    }

    [Fact]
    public async Task Answer_ShouldKeepTheLanguageItAlreadyNames_WhenItIsReplayed()
    {
        var headers = await AnswerAsync("uz", 200, "application/json", before: response =>
        {
            response.Headers.ContentLanguage = "ru";
            response.Headers.Vary = "Origin";
        });

        headers.ContentLanguage.ToString().Should().Be("ru");
        headers.Vary.ToArray().Should().Equal("Origin", "Accept-Language");
    }

    private static async Task<IHeaderDictionary> AnswerAsync(
        string? acceptLanguage,
        int status,
        string? contentType,
        bool isEnabled = true,
        Action<HttpResponse>? before = null)
    {
        await using var services = Services(isEnabled);
        var app = new ApplicationBuilder(services).UseReaderLanguage();
        app.Run(context =>
        {
            context.Response.StatusCode = status;
            context.Response.ContentType = contentType;
            before?.Invoke(context.Response);
            return Task.CompletedTask;
        });
        var context = Request(services, acceptLanguage);
        var response = new StartingResponse();
        context.Features.Set<IHttpResponseFeature>(response);

        await app.Build()(context);
        await response.StartAsync();

        return response.Headers;
    }

    private static ServiceProvider Services(bool isEnabled = true) => new ServiceCollection()
        .AddLogging()
        .AddReaderLanguage()
        .ConfigureValidation(options =>
        {
            options.Translation.Enabled = isEnabled;
            options.Translation.DefaultCulture = "en";
            options.Translation.SupportedCultures.AddRange(["en", "ru", "uz"]);
        })
        .BuildServiceProvider();

    private static DefaultHttpContext Request(IServiceProvider services, string? acceptLanguage)
    {
        var context = new DefaultHttpContext { RequestServices = services };
        if (acceptLanguage is not null)
            context.Request.Headers.AcceptLanguage = acceptLanguage;

        return context;
    }

    /// <summary>Runs the callbacks a server runs before it sends the headers.</summary>
    private sealed class StartingResponse : HttpResponseFeature
    {
        private readonly Stack<Func<Task>> _callbacks = new();

        /// <inheritdoc />
        public override void OnStarting(Func<object, Task> callback, object state) => _callbacks.Push(() => callback(state));

        /// <summary>Runs the callbacks, the last one added first.</summary>
        public async Task StartAsync()
        {
            while (_callbacks.TryPop(out var callback))
                await callback();
        }
    }
}
