using System.Text;
using AwesomeAssertions;
using WoW.Two.Sdk.Beta.Be.Foundation.Results;
using WoW.Two.Sdk.Beta.Be.Scfd.Extraction;
using WoW.Two.Sdk.Beta.Be.Scfd.Posts;
using WoW.Two.Sdk.Beta.Be.Scfd.Reads;
using WoW.Two.Sdk.Beta.Be.Sources.Readers;
using WoW.Two.Sdk.Beta.Be.Scfd.Registration;
using WoW.Two.Sdk.Beta.Be.Scfd.Search;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources;
using WoW.Two.Sdk.Beta.Be.Scfd.Tenants;
using WoW.Two.Sdk.Beta.Be.Sources.PostPublishers.Models;
using Xunit;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Testing.Reads;

/// <summary>Specifies source discovery and post reads over both broker forms.</summary>
public abstract class ScfdReadBrokerConformance
{
    /// <summary>Gets the registry used to create isolated search data.</summary>
    protected abstract IRegistrationBroker Registry { get; }

    /// <summary>Gets the broker used to save the search data.</summary>
    protected abstract IPostBroker Posts { get; }

    /// <summary>Gets the read broker under test.</summary>
    protected abstract IScfdReadBroker Broker { get; }

    /// <summary>Gets the implementation's clock.</summary>
    protected abstract TimeProvider Clock { get; }

    /// <summary>Clients can discover sources before capture and read a post with its original link afterward.</summary>
    [Fact]
    public async Task Reads_ShouldDiscoverPostSourcesAndOpenCanonicalPosts()
    {
        string slug = $"post-search-{Guid.NewGuid():N}";
        var tenant = (await Registry.RegisterTenantAsync(new TenantRegistration { Slug = slug, Name = slug })).ValueOrThrow();
        var publisher = (await Registry.DeclarePostPublisherAsync(new PostPublisherSpec { Key = "arts_publisher", Name = "Arts publisher", Description = null }))
            .ValueOrThrow();
        var hiddenPublisher = (await Registry.DeclarePostPublisherAsync(new PostPublisherSpec { Key = "hidden_publisher", Name = "Hidden publisher", Description = null }))
            .ValueOrThrow();
        var source = await RegisterPostSourceAsync("public", PostSourcePermission.Open);
        var hiddenPostSource = await RegisterPostSourceAsync("denied", PostSourcePermission.Denied);
        (await Registry.UpdatePostSourceAsync(source.Id, new PostSourceUpdate { PostPublisherId = publisher.Id, Name = "Arts channel" })).ValueOrThrow();
        (await Registry.UpdatePostSourceAsync(hiddenPostSource.Id, new PostSourceUpdate { PostPublisherId = hiddenPublisher.Id })).ValueOrThrow();

        var directory = (await Broker.GetAllPostSources()).ValueOrThrow();
        var selected = directory.PostSources.Should().ContainSingle().Which;
        selected.Id.Should().Be(source.Id);
        selected.PostPublisherId.Should().Be(publisher.Id);
        selected.Name.Should().Be("Arts channel");
        directory.PostPublishers.Should().ContainSingle().Which.Should().Be(new PostSearchPublisher(publisher.Id, publisher.Name));

        var firstPost = await SaveAsync(source, "opening", "Gallery opening", Clock.GetUtcNow());
        var post = (await Broker.GetPostById(firstPost)).ValueOrThrow();

        post.Id.Should().Be(firstPost);
        post.Base.Title.Should().Be("Gallery opening");
        post.Links.Should().ContainSingle().Which.PostSourceId.Should().Be(selected.Id);
    }

    private async Task<PostSourceModel> RegisterPostSourceAsync(string name, PostSourcePermission permission) =>
        (await Registry.RegisterPostSourceAsync(new PostSourceRegistration
        {
            Family = PostSourceFamily.Site, Handle = $"{name}.example", Permission = permission,
            Posture = PostSourcePosture.OwnFetch,
        })).ValueOrThrow();

    private async Task<Guid> SaveAsync(PostSourceModel source, string slug, string title, DateTimeOffset published)
    {
        string url = $"https://{source.Handle}/{slug}";
        string text = $"Local prints from the city museum for {slug}.";
        var capture = new Capture
        {
            ExternalKey = url, Url = url, FinalUrl = url, RequestUrl = url, CapturedAtUtc = Clock.GetUtcNow(), PublishedAtUtc = published,
            HttpStatus = 200, ContentProjection = text, Body = Encoding.UTF8.GetBytes(text),
        };
        var post = new PostEnvelope
        {
            Title = title, Text = text, Kind = PostKind.Event,
            Dates = [new() { Role = DateRole.Start, Value = published.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture),
                Precision = DatePrecision.Day }],
            Extraction = new ExtractionStamp { NormVersion = "test@1", RulesVersion = "test@1" },
        };

        return (await Posts.SaveCaptureAsync(source.Id, null, capture, post)).ValueOrThrow().Post.Id;
    }
}
