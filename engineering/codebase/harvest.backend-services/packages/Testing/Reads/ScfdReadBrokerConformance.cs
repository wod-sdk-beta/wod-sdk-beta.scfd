using System.Text;
using AwesomeAssertions;
using WoW.Two.Sdk.Beta.Be.Foundation.Results;
using WoW.Two.Sdk.Beta.Be.Harvest.Containers;
using WoW.Two.Sdk.Beta.Be.Harvest.Extraction;
using WoW.Two.Sdk.Beta.Be.Harvest.Posts;
using WoW.Two.Sdk.Beta.Be.Harvest.Reads;
using WoW.Two.Sdk.Beta.Be.Sources.Readers;
using WoW.Two.Sdk.Beta.Be.Harvest.Registration;
using WoW.Two.Sdk.Beta.Be.Harvest.Search;
using WoW.Two.Sdk.Beta.Be.Harvest.Sources;
using WoW.Two.Sdk.Beta.Be.Harvest.Tenants;
using Xunit;

namespace WoW.Two.Sdk.Beta.Be.Harvest.Testing.Reads;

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
    public async Task Reads_ShouldDiscoverSourcesAndOpenCanonicalPosts()
    {
        string slug = $"post-search-{Guid.NewGuid():N}";
        var tenant = (await Registry.RegisterTenantAsync(new TenantRegistration { Slug = slug, Name = slug })).ValueOrThrow();
        var container = (await Registry.RegisterContainerAsync(new ContainerRegistration { Kind = ContainerKind.Private, TenantId = tenant.Id }))
            .ValueOrThrow();
        var group = (await Registry.DeclareSourceGroupAsync(new SourceGroupDeclaration { ContainerId = container.Id, Name = "Arts publisher" }))
            .ValueOrThrow();
        var hiddenGroup = (await Registry.DeclareSourceGroupAsync(new SourceGroupDeclaration { ContainerId = container.Id, Name = "Hidden publisher" }))
            .ValueOrThrow();
        var source = await RegisterSourceAsync(container.Id, "public", SourcePermission.Open);
        var hiddenSource = await RegisterSourceAsync(container.Id, "denied", SourcePermission.Denied);
        (await Registry.UpdateSourceAsync(source.Id, new SourceUpdate { GroupId = group.Id, Name = "Arts channel" })).ValueOrThrow();
        (await Registry.UpdateSourceAsync(hiddenSource.Id, new SourceUpdate { GroupId = hiddenGroup.Id })).ValueOrThrow();

        var directory = (await Broker.GetAllSources(container.Id)).ValueOrThrow();
        var selected = directory.Sources.Should().ContainSingle().Which;
        selected.Id.Should().Be(source.Id);
        selected.GroupId.Should().Be(group.Id);
        selected.Name.Should().Be("Arts channel");
        directory.Groups.Should().ContainSingle().Which.Should().Be(new PostSearchSourceGroup(group.Id, group.Name));

        var firstPost = await SaveAsync(source, "opening", "Gallery opening", Clock.GetUtcNow());
        var post = (await Broker.GetPostById(container.Id, firstPost)).ValueOrThrow();

        post.Id.Should().Be(firstPost);
        post.Base.Title.Should().Be("Gallery opening");
        post.Links.Should().ContainSingle().Which.SourceId.Should().Be(selected.Id);
    }

    private async Task<SourceModel> RegisterSourceAsync(Guid containerId, string name, SourcePermission permission) =>
        (await Registry.RegisterSourceAsync(new SourceRegistration
        {
            ContainerId = containerId, Family = SourceFamily.Site, Handle = $"{name}.example", Permission = permission,
            Coverage = SourceCoverage.Whole, Completeness = SourceCompleteness.Complete, Posture = SourcePosture.OwnFetch,
        })).ValueOrThrow();

    private async Task<Guid> SaveAsync(SourceModel source, string slug, string title, DateTimeOffset published)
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

        return (await Posts.SaveCaptureAsync(source.ContainerId, source.Id, null, capture, post)).ValueOrThrow().Post.Id;
    }
}
