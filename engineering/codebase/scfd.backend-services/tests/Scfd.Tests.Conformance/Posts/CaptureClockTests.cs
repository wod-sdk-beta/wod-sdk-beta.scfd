using System.Text;
using AwesomeAssertions;
using Microsoft.Extensions.DependencyInjection;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Enums;
using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Collection.Readers;
using WoD.Sdk.Beta.Be.Scfd.Extraction;
using WoD.Sdk.Beta.Be.Scfd.Posts;
using WoD.Sdk.Beta.Be.Scfd.Registration;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.Scfd.Steps;
using WoD.Sdk.Beta.Be.Scfd.Testing.Registration;

namespace Scfd.Tests.Conformance.Posts;

/// <summary>Checks that a capture dated too far ahead of the store's clock is refused.</summary>
/// <remarks>A capture made in the store's own host carries the same clock, so only HTTP needs the rule.</remarks>
public sealed class CaptureClockTests(PostClientFixture client) : IClassFixture<PostClientFixture>
{
    [Fact]
    public async Task SaveCapture_ShouldRefuseACaptureFarAheadOfTheStoresClock_WhenItArrivesOverHttp()
    {
        var posts = client.Services.GetRequiredService<IPostBroker>();
        string host = Guid.NewGuid().ToString("N") + ".example";
        var source = await client.Declarer.DeclareContentSourceAsync(new ContentSourceRegistration
        {
            Spec = ContentSourceSpecs.Web(host, ContentSourceReadMethod.Sitemap) with { ContentPublisherKey = await client.Declarer.PublisherKeyAsync(host) },
        });
        var id = source.Should().BeOfType<Result<ContentSourceModel>.Success>().Subject.Value.Id;

        var refused = await posts.SaveCaptureAsync(id, null, Capture(host, minutesAhead: 6), Envelope());
        var saved = await posts.SaveCaptureAsync(id, null, Capture(host, minutesAhead: 4), Envelope());

        var error = refused.Should().BeOfType<Result<CaptureSaveResult>.Failure>().Subject.Error;
        error.Type.Should().Be(AppErrorType.Validation);
        error.Message.Should().Be("CapturedAtUtc is more than 5 minutes ahead of the store's clock.");
        saved.Should().BeOfType<Result<CaptureSaveResult>.Success>("a clock that runs a little ahead keeps working").Subject.Value.IsPostCreated.Should().BeTrue();
    }

    private Capture Capture(string host, int minutesAhead)
    {
        return new()
        {
            ExternalKey = "ahead", Url = $"https://{host}/ahead", RequestUrl = $"https://{host}/ahead", FinalUrl = $"https://{host}/ahead",
            CapturedAtUtc = client.Clock.GetUtcNow().ToUniversalTime().AddMinutes(minutesAhead), Body = Encoding.UTF8.GetBytes("ahead"), ContentProjection = "ahead",
            ContentType = "text/html", HttpStatus = 200,
        };
    }

    private static PostEnvelope Envelope()
    {
        return new()
        {
            Title = "Ahead", Text = "Ahead", Type = PostType.Event, Extraction = new ExtractionStamp { NormVersion = "test@1", RulesVersion = "test@1" },
        };
    }
}
