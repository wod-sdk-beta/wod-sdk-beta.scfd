using WoW.Two.Sdk.Beta.Be.Scfd.Subjects.Enums;
using System.Net;
using System.Text;
using AwesomeAssertions;
using Microsoft.Extensions.DependencyInjection;
using WoW.Two.Sdk.Beta.Be.Foundation.Errors;
using WoW.Two.Sdk.Beta.Be.Foundation.Results;
using WoW.Two.Sdk.Beta.Be.Scfd.Client;
using WoW.Two.Sdk.Beta.Be.Scfd.Client.Subjects;
using WoW.Two.Sdk.Beta.Be.Scfd.Subjects;

namespace Scfd.Tests.Unit.Client;

/// <summary>The subject client's routes and its mapping of the service's answers; the happy path is conformance's.</summary>
public sealed class ApiSubjectsBrokerTests
{
    [Fact]
    public async Task Requests_ShouldEscapeEveryParameter()
    {
        var subject = Guid.NewGuid();
        var (broker, handler) = Broker(new StubHandler(HttpStatusCode.OK, """{"data":{"data":[],"next":"","hasMore":false}}"""));

        await broker.SearchAsync("Неделя моды & co", SubjectType.Event, "style-fashion", 5);

        handler.Paths[^1].Should().Be($"/api/subjects?q=%D0%9D%D0%B5%D0%B4%D0%B5%D0%BB%D1%8F%20%D0%BC%D0%BE%D0%B4%D1%8B%20%26%20co"
            + "&type=event&domain=style-fashion&limit=5");

        await broker.ListPostsAsync(subject, 2024, SubjectRoleType.Report, 10, "ab+c/d=");

        handler.Paths[^1].Should().Be($"/api/subjects/{subject}/posts?year=2024&role=report&limit=10&cursor=ab%2Bc%2Fd%3D");

        await broker.CalendarAsync(new DateOnly(2026, 1, 1), new DateOnly(2026, 12, 31));

        handler.Paths[^1].Should().Be($"/api/subjects/calendar?from=2026-01-01&to=2026-12-31");

        await broker.PullEventsAsync(limit: 3, domain: "style-fashion");

        handler.Paths[^1].Should().Be($"/api/subjects/events?limit=3&domain=style-fashion");

        await broker.GetAsync(subject);

        handler.Paths[^1].Should().Be($"/api/subjects/{subject}");
    }

    [Theory]
    [InlineData(HttpStatusCode.BadRequest, AppErrorType.Validation)]
    [InlineData(HttpStatusCode.Unauthorized, AppErrorType.Unauthorized)]
    [InlineData(HttpStatusCode.Forbidden, AppErrorType.Forbidden)]
    [InlineData(HttpStatusCode.NotFound, AppErrorType.NotFound)]
    public async Task Get_ShouldMapTheStatus_WhenTheServiceAnswersAProblem(HttpStatusCode status, AppErrorType expected)
    {
        var (broker, _) = Broker(new StubHandler(status, """{"title":"Problem","detail":"No subject."}"""));

        var error = (await broker.GetAsync(Guid.NewGuid())).Should().BeOfType<Result<SubjectTimelineModel>.Failure>().Which.Error;

        (error.Type, error.Message).Should().Be((expected, "No subject."));
    }

    private static (ISubjectsBroker Broker, StubHandler Handler) Broker(StubHandler handler)
    {
        var services = new ServiceCollection();
        services.AddScfdClient(options =>
        {
            options.BaseAddress = new Uri("http://harvest.test");
            options.ApiKey = "hv_UnitTestKey000000000000000000000";
        });
        services.AddScfdSubjectClient();
        services.ConfigureHttpClientDefaults(builder => builder.ConfigurePrimaryHttpMessageHandler(() => handler));
        return (services.BuildServiceProvider().GetRequiredService<ISubjectsBroker>(), handler);
    }

    /// <summary>Answers every request with one canned response and remembers each path.</summary>
    private sealed class StubHandler(HttpStatusCode status, string body) : HttpMessageHandler
    {
        public List<string> Paths { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Paths.Add(request.RequestUri!.PathAndQuery);
            return Task.FromResult(new HttpResponseMessage(status) { Content = new StringContent(body, Encoding.UTF8, "application/json") });
        }
    }
}
