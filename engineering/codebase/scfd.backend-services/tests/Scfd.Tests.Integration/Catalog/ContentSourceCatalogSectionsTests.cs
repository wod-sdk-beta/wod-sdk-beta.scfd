using WoD.Sdk.Beta.Be.Platforms.Enums;
using WoD.Sdk.Beta.Be.Files.Testing.Fakes;
using WoD.Sdk.Beta.Be.Scfd.Testing.Registration;
using AwesomeAssertions;
using Npgsql;
using Scfd.Tests.Integration.ContentPackages;
using Scfd.Tests.Integration.Delivery;
using Scfd.Tests.Integration.Posts;
using Scfd.Tests.Shared;
using Microsoft.Extensions.DependencyInjection;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Collection.Readers;
using WoD.Sdk.Beta.Be.Scfd.Delivery;
using WoD.Sdk.Beta.Be.Scfd.Module;
using WoD.Sdk.Beta.Be.Scfd.Module.Delivery;
using WoD.Sdk.Beta.Be.Scfd.Module.Persistence;
using WoD.Sdk.Beta.Be.Scfd.Module.Posts;
using WoD.Sdk.Beta.Be.Scfd.Module.Registration;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.Scfd.Posts;
using WoD.Sdk.Beta.Be.Scfd.Registration;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.Scfd.Steps;
using WoD.Sdk.Beta.Be.Scfd.Sources.Enums;

namespace Scfd.Tests.Integration.Catalog;

/// <summary><c>ReconcileScfdContentSourceSectionsAsync</c> for a source whose entry the instance turned off.</summary>
public sealed class ContentSourceCatalogSectionsTests
{
    [Fact]
    public async Task BootStaging_ShouldSkipAContentSourceTheInstanceTurnedOff_AndStageItOnceItsEntryIsOn()
    {
        await using var database = await ScfdTestDatabase.CreateMigratedAsync("catalog-sections");
        var adapter = new SectionAdapter();
        var services = new ServiceCollection().AddLogging().AddSingleton<TimeProvider>(TimeProvider.System).AddSingleton<ISourceAdapter>(adapter);
        services.AddScfd().Configure(options => options.ConnectionString = database);
        services.AddFakeFiles();
        await using var provider = services.BuildServiceProvider(validateScopes: true);
        await provider.MigrateScfdOnStartupAsync("catalog-sections");
        await using var scope = provider.CreateAsyncScope();
        var registry = scope.ServiceProvider.GetRequiredService<IRegistrationBroker>();
        var off = await RegisterAsync(registry, "offpublisher");
        var on = await RegisterAsync(registry, "onpublisher");

        (await PipelineContentSourcesAsync(registry)).Should().BeEmpty("the adapter declared no sections when the sources were registered");

        await CatalogSql.TurnOffAsync(database, off);
        adapter.IsDeclaring = true;

        await provider.ReconcileScfdContentSourceSectionsAsync([off, on], default);

        (await PipelineContentSourcesAsync(registry)).Should().Equal([on], "the off source is skipped at boot");

        await CatalogSql.SetAsync(database, CatalogSql.Key, true);
        await provider.ReconcileScfdContentSourceSectionsAsync([off, on], default);

        (await PipelineContentSourcesAsync(registry)).Should().BeEquivalentTo([on, off], "turning the entry on stages it at the next boot");
    }

    [Fact]
    public async Task BootStaging_ShouldStageOnlyAcceptedContentSources_AndDoNothingForAnEmptyList()
    {
        await using var database = await ScfdTestDatabase.CreateMigratedAsync("catalog-sections");
        var adapter = new SectionAdapter();
        var services = new ServiceCollection().AddLogging().AddSingleton<TimeProvider>(TimeProvider.System).AddSingleton<ISourceAdapter>(adapter);
        services.AddScfd().Configure(options => options.ConnectionString = database);
        services.AddFakeFiles();
        await using var provider = services.BuildServiceProvider(validateScopes: true);
        await provider.MigrateScfdOnStartupAsync("catalog-sections");
        await using var scope = provider.CreateAsyncScope();
        var registry = scope.ServiceProvider.GetRequiredService<IRegistrationBroker>();
        var accepted = await RegisterAsync(registry, "acceptedpublisher");
        var absent = await RegisterAsync(registry, "absentpublisher");
        adapter.IsDeclaring = true;

        await provider.ReconcileScfdContentSourceSectionsAsync([], default);

        (await PipelineContentSourcesAsync(registry)).Should().BeEmpty("an empty list stages nothing");

        await provider.ReconcileScfdContentSourceSectionsAsync([accepted], default);

        (await PipelineContentSourcesAsync(registry)).Should().Equal([accepted], "a source this host did not load gets no section");

        await provider.ReconcileScfdContentSourceSectionsAsync([accepted], default);

        (await PipelineContentSourcesAsync(registry)).Should().Equal([accepted], "a rerun adds nothing");
        absent.Should().NotBeEmpty();
    }

    [Fact]
    public async Task BootStaging_ShouldGiveANewSectionTheImportedPosts_AndLinkNothingTwice()
    {
        await using var database = await ScfdTestDatabase.CreateMigratedAsync("catalog-sections");
        var adapter = new SectionAdapter();
        var services = new ServiceCollection().AddLogging().AddSingleton<TimeProvider>(TimeProvider.System).AddSingleton<ISourceAdapter>(adapter);
        services.AddScfd().Configure(options => options.ConnectionString = database);
        services.AddFakeFiles();
        services.AddScfdPosts().AddScfdDelivery();
        await using var provider = services.BuildServiceProvider(validateScopes: true);
        await provider.MigrateScfdOnStartupAsync("catalog-sections");
        await using var scope = provider.CreateAsyncScope();
        var registry = scope.ServiceProvider.GetRequiredService<IRegistrationBroker>();
        var source = await RegisterAsync(registry, "importedpublisher");
        const string url = "https://www.instagram.com/p/imported/";
        var imported = Value(await scope.ServiceProvider.GetRequiredService<IPostBroker>().SaveCaptureAsync(source, null, new Capture
        {
            ExternalKey = "imported", Url = url, RequestUrl = url, FinalUrl = url, CapturedAtUtc = DateTimeOffset.UtcNow,
            Body = "text"u8.ToArray(), ContentProjection = "text", HttpStatus = 200, ContentType = "text/html",
        }, PostStoreTests.Envelope("Imported", "text"))).Post.Id;
        adapter.IsDeclaring = true;

        // An import that runs beside the staging holds the posts lock, so the staging must wait for it.
        await using (var writer = new NpgsqlConnection(database))
        {
            await writer.OpenAsync();
            await using var held = await writer.BeginTransactionAsync();
            await writer.LockPostsAsync(held, CancellationToken.None);
            var staging = provider.ReconcileScfdContentSourceSectionsAsync([source], default);
            await PostsLock.WaitForWaitersAsync(database, 1);
            await held.CommitAsync();
            await staging;
        }

        var section = Value(await registry.ListPipelinesAsync()).Single().Id;
        var tenant = Value(await registry.RegisterTenantAsync(new() { Slug = "sections", Name = "Sections" })).Id;
        var delivery = scope.ServiceProvider.GetRequiredService<IDeliveryBroker>();
        var subscription = Value(await delivery.SubscribeAsync(new() { TenantId = tenant, PipelineId = section, BackfillModeType = BackfillModeType.Live })).Id;
        (await delivery.PullUntilAsync(subscription, page => page.Data.Count >= 1, cursor: null, limit: 100)).Data.Select(item => item.PostId).Should().Equal(imported);

        await provider.ReconcileScfdContentSourceSectionsAsync([source], default);

        (await ContentStoreProbe.ScalarAsync<long>(database, "SELECT count(*) FROM scfd.post_link_pipelines")).Should().Be(1, "a rerun links nothing");
    }

    private static async Task<Guid> RegisterAsync(IRegistrationBroker registry, string handle) =>
        Value(await registry.Declarer().DeclareContentSourceAsync(new ContentSourceRegistration
        {
            Spec = ContentSourceSpecs.Instagram(handle) with { ContentPublisherKey = await registry.Declarer().PublisherKeyAsync(handle) },
        })).Id;

    private static async Task<Guid[]> PipelineContentSourcesAsync(IRegistrationBroker registry) =>
        [.. Value(await registry.ListPipelinesAsync()).Select(pipeline => pipeline.ContentSourceId)];

    private static T Value<T>(Result<T> result) where T : notnull => result is Result<T>.Success success ? success.Value
        : throw new InvalidOperationException(((Result<T>.Failure)result).Error.Message);

    /// <summary>An Instagram adapter that declares one passive section once <see cref="IsDeclaring"/> is on.</summary>
    private sealed class SectionAdapter : ISourceAdapter, IContentSourceSectionCatalog
    {
        internal bool IsDeclaring { get; set; }

        public string Key => "section-fixture";


        public bool CanServe(ContentSourceModel source) => source.PlatformInstanceType == PlatformInstanceType.Instagram;

        public AdapterDescriptor Describe(ContentSourceModel source) => new()
        {
            SourceUrl = $"https://www.instagram.com/{source.Url.AbsolutePath.Trim('/')}/", HostKey = "www.instagram.com",
            Steps = [new() { Key = "profile", RoleType = StepRoleType.Enumerate }],
            Plans = new Dictionary<WorkType, IReadOnlyList<string>> { [WorkType.Capture] = ["profile"] },
        };

        IReadOnlyList<ContentSourceSectionDefinition> IContentSourceSectionCatalog.Sections(ContentSourceModel source) => IsDeclaring
            ? [new("Profile", Describe(source).SourceUrl!, "en") { IsRestrictedToPath = false }] : [];
    }
}
