using AwesomeAssertions;
using Microsoft.Extensions.DependencyInjection;
using Scfd.Tests.Shared;
using WoD.Sdk.Beta.Be.Files.Testing.Fakes;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Collection.Readers;
using WoD.Sdk.Beta.Be.Scfd.Extraction;
using WoD.Sdk.Beta.Be.Scfd.Module;
using WoD.Sdk.Beta.Be.Scfd.Module.Posts;
using WoD.Sdk.Beta.Be.Scfd.Posts;
using WoD.Sdk.Beta.Be.Scfd.Registration;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.Scfd.Testing.Registration;
using WoD.Sdk.Beta.Be.ScfdAdapters.Instagram;

namespace ScfdAdapters.Tests.Integration.Instagram;

/// <summary>The duplicate check reads Instagram's media addresses as its package describes them.</summary>
[Collection(ContentSourceDeliveryCollection.Name)]
public sealed class InstagramSignedMediaTests
{
    private const string Text = "On March 5 at 16:30 Teplo hosts a masterclass on creating the atmosphere of a spring holiday.";

    [Theory]
    [InlineData("https://scontent.example.cdninstagram.com/post.jpg", true)]
    [InlineData("https://scontent.example.fbcdn.net/post.jpg", true)]
    [InlineData("https://images.example.test/post.jpg", false)]
    public async Task SaveCapture_ShouldGroupTwoCopies_WhoseImageDiffersInItsSignatureAlone_OnlyOnASignedHost(string image, bool isGrouped)
    {
        await using var database = await ContentSourcePostgres.NewDatabaseAsync();
        var services = new ServiceCollection().AddLogging();
        services.AddScfd().Configure(options => options.ConnectionString = database);
        services.AddFakeFiles();
        services.AddScfdPosts();
        services.AddScfdInstagram();
        await using var provider = services.BuildServiceProvider(validateScopes: true);
        await provider.MigrateScfdOnStartupAsync("instagram-signed-media-fixture");
        await using var scope = provider.CreateAsyncScope();
        var registry = scope.ServiceProvider.GetRequiredService<IRegistrationBroker>();
        var source = (await registry.Declarer().DeclareContentSourceAsync(new ContentSourceRegistration
        {
            Spec = ContentSourceSpecs.Instagram("teplofest") with { ContentPublisherKey = await registry.Declarer().PublisherKeyAsync("teplofest") },
        })).ValueOrThrow().Id;
        var posts = scope.ServiceProvider.GetRequiredService<IPostBroker>();

        var original = (await SaveAsync(posts, source, "original", image + "?signature=first")).ValueOrThrow();
        var copy = (await SaveAsync(posts, source, "copy", image + "?signature=second")).ValueOrThrow();

        copy.Post.Id.Should().NotBe(original.Post.Id);
        (copy.Post.Links.Single().Duplicate is not null).Should().Be(isGrouped);
    }

    private static Task<Result<CaptureSaveResult>> SaveAsync(
        IPostBroker posts,
        Guid source,
        string post,
        string image)
    {
        string url = $"https://www.instagram.com/p/{post}/";

        return posts.SaveCaptureAsync(source, null, new Capture
        {
            ExternalKey = post, OriginKey = url, Url = url, RequestUrl = url, FinalUrl = url, HttpStatus = 200, ContentType = "text/html",
            CapturedAtUtc = new DateTimeOffset(2026, 3, 1, 9, 0, 0, TimeSpan.Zero),
            Body = System.Text.Encoding.UTF8.GetBytes(post), ContentProjection = Text,
        }, new PostEnvelope
        {
            Type = PostType.Event, Title = "Masterclass", Text = Text, Language = new PostLanguage { Code = "en" },
            Media = [new PostMedia { Type = MediaType.Image, Url = image }],
            Extraction = new ExtractionStamp { NormVersion = "test@1", RulesVersion = "test@1" },
        });
    }
}
