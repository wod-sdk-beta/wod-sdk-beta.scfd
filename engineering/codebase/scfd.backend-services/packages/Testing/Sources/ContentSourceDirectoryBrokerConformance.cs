using System.Text;
using AwesomeAssertions;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Foundation.Time;
using WoD.Sdk.Beta.Be.Scfd.Extraction;
using WoD.Sdk.Beta.Be.Scfd.Posts;
using WoD.Sdk.Beta.Be.Scfd.Collection.Readers;
using WoD.Sdk.Beta.Be.Scfd.Registration;
using WoD.Sdk.Beta.Be.Scfd.Search;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.Scfd.Tenants;
using WoD.Sdk.Beta.Be.Scfd.Testing.Registration;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Enums;
using Xunit;

namespace WoD.Sdk.Beta.Be.Scfd.Testing.Sources;

/// <summary>Specifies the directory of available sources over both broker forms.</summary>
public abstract class ContentSourceDirectoryBrokerConformance
{
    /// <summary>Gets the registry used to create isolated search data.</summary>
    protected abstract IRegistrationBroker Registry { get; }

    /// <summary>Gets the declarations the suite seeds its sources through: no contract call registers one.</summary>
    protected abstract IContentSourceDeclarer Declarer { get; }

    /// <summary>Gets the broker used to save the search data.</summary>
    protected abstract IPostBroker Posts { get; }

    /// <summary>Gets the directory broker under test.</summary>
    protected abstract IContentSourceDirectoryBroker Broker { get; }

    /// <summary>Gets the implementation's clock.</summary>
    protected abstract IUtcClock Clock { get; }

    /// <summary>Files a source under a catalog entry and turns the entry off.</summary>
    /// <param name="source">The source the entry covers.</param>
    protected abstract Task TurnOffCatalogEntryAsync(ContentSourceModel source);

    /// <summary>A client finds a source before its first capture, and a saved post names the source it chose.</summary>
    [Fact]
    public async Task GetAvailable_ShouldListTheSourcesThatAreOn_WithTheirPublishers()
    {
        string slug = $"post-search-{Guid.NewGuid():N}";
        var tenant = (await Registry.RegisterTenantAsync(new TenantRegistration { Slug = slug, Name = slug })).ValueOrThrow();
        var source = await RegisterContentSourceAsync("public");
        var turnedOff = await RegisterContentSourceAsync("off");
        turnedOff.ContentPublisherId.Should().NotBe(source.ContentPublisherId, "each site files under its own publisher");
        await TurnOffCatalogEntryAsync(turnedOff);
        var publisher = (await Registry.GetAllContentPublishersAsync()).ValueOrThrow().Single(item => item.Id == source.ContentPublisherId);

        var directory = (await Broker.GetAvailableContentSourcesAsync()).ValueOrThrow();
        var selected = directory.ContentSources.Should().ContainSingle().Which;
        selected.Id.Should().Be(source.Id);
        selected.ContentPublisherId.Should().Be(publisher.Id);
        selected.Name.Should().Be(source.Name);
        directory.ContentPublishers.Should().ContainSingle().Which.Should().Be(new PostSearchPublisher(publisher.Id, publisher.Name));

        var firstPost = await SaveAsync(source, "opening", "Gallery opening", Clock.UtcNow);
        var post = (await Posts.GetPostAsync(firstPost)).ValueOrThrow();

        post.Id.Should().Be(firstPost);
        post.Base.Title.Should().Be("Gallery opening");
        post.Links.Should().ContainSingle().Which.ContentSourceId.Should().Be(selected.Id);
    }

    private async Task<ContentSourceModel> RegisterContentSourceAsync(string name)
    {
        return (await Declarer.DeclareContentSourceAsync(new ContentSourceRegistration
        {
            Spec = ContentSourceSpecs.Web($"{name}.example", ContentSourceReadMethod.Sitemap) with { ContentPublisherKey = await Declarer.PublisherKeyAsync($"{name}.example") },
        })).ValueOrThrow();
    }

    private async Task<Guid> SaveAsync(
        ContentSourceModel source,
        string slug,
        string title,
        DateTimeOffset published)
    {
        string url = $"https://{source.Url.IdnHost}/{slug}";
        string text = $"Local prints from the city museum for {slug}.";
        var capture = new Capture
        {
            ExternalKey = url, Url = url, FinalUrl = url, RequestUrl = url, CapturedAtUtc = Clock.UtcNow, PublishedAtUtc = published,
            HttpStatus = 200, ContentProjection = text, Body = Encoding.UTF8.GetBytes(text),
        };
        var post = new PostEnvelope
        {
            Title = title, Text = text, Type = PostType.Event,
            Dates = [new() { RoleType = DateRoleType.Start, Value = published.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture),
                PrecisionLevel = DatePrecisionLevel.Day }],
            Extraction = new ExtractionStamp { NormVersion = "test@1", RulesVersion = "test@1" },
        };

        return (await Posts.SaveCaptureAsync(source.Id, null, capture, post)).ValueOrThrow().Post.Id;
    }
}
