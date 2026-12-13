using WoD.Sdk.Beta.Be.Platforms.Enums;
using WoD.Sdk.Beta.Be.Files.Testing.Fakes;
using WoD.Sdk.Beta.Be.Scfd.Testing.Registration;
using AwesomeAssertions;
using Scfd.Tests.Shared;
using Microsoft.Extensions.DependencyInjection;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Module;
using WoD.Sdk.Beta.Be.Scfd.Module.Registration;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.Scfd.Registration;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.Scfd.Steps;
using WoD.Sdk.Beta.Be.Scfd.Sources.Enums;

namespace Scfd.Tests.Integration.Catalog;

/// <summary><c>ReconcileScfdPostSourceSectionsAsync</c> for a source whose entry the instance turned off.</summary>
public sealed class PostSourceCatalogSectionsTests
{
    [Fact]
    public async Task BootStaging_ShouldSkipAPostSourceTheInstanceTurnedOff_AndStageItOnceItsEntryIsOn()
    {
        string database = (await PostgresServer.SharedAsync()).NewDatabase("catalog-sections");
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

        (await PipelinePostSourcesAsync(registry)).Should().BeEmpty("the adapter declared no sections when the sources were registered");

        await CatalogSql.TurnOffAsync(database, off);
        adapter.IsDeclaring = true;

        await provider.ReconcileScfdPostSourceSectionsAsync(default);

        (await PipelinePostSourcesAsync(registry)).Should().Equal([on], "the off source is skipped at boot");

        await CatalogSql.SetAsync(database, CatalogSql.Key, true);
        await provider.ReconcileScfdPostSourceSectionsAsync(default);

        (await PipelinePostSourcesAsync(registry)).Should().BeEquivalentTo([on, off], "turning the entry on stages it at the next boot");
    }

    private static async Task<Guid> RegisterAsync(IRegistrationBroker registry, string handle) =>
        Value(await registry.Declarer().DeclarePostSourceAsync(new PostSourceRegistration
        {
            Spec = PostSourceSpecs.Instagram(handle) with { ContentPublisherKey = await registry.Declarer().PublisherKeyAsync(handle) },
        })).Id;

    private static async Task<Guid[]> PipelinePostSourcesAsync(IRegistrationBroker registry) =>
        [.. Value(await registry.ListPipelinesAsync()).Select(pipeline => pipeline.PostSourceId)];

    private static T Value<T>(Result<T> result) where T : notnull => result is Result<T>.Success success ? success.Value
        : throw new InvalidOperationException(((Result<T>.Failure)result).Error.Message);

    /// <summary>An Instagram adapter that declares one passive section once <see cref="IsDeclaring"/> is on.</summary>
    private sealed class SectionAdapter : ISourceAdapter, IPostSourceSectionCatalog
    {
        internal bool IsDeclaring { get; set; }

        public string Key => "section-fixture";


        public bool CanServe(PostSourceModel source) => source.PlatformInstanceType == PlatformInstanceType.Instagram;

        public AdapterDescriptor Describe(PostSourceModel source) => new()
        {
            SourceUrl = $"https://www.instagram.com/{source.Url.AbsolutePath.Trim('/')}/", HostKey = "www.instagram.com",
            Steps = [new() { Key = "profile", RoleType = StepRoleType.Enumerate }],
            Plans = new Dictionary<WorkType, IReadOnlyList<string>> { [WorkType.Capture] = ["profile"] },
        };

        IReadOnlyList<PostSourceSectionDefinition> IPostSourceSectionCatalog.Sections(PostSourceModel source) => IsDeclaring
            ? [new("Profile", Describe(source).SourceUrl!, "en") { IsRestrictedToPath = false }] : [];
    }
}
