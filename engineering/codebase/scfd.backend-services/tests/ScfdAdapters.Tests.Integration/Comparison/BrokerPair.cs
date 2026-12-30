using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using WoD.Sdk.Beta.Be.Scfd.Collection.Collection;
using WoD.Sdk.Beta.Be.Scfd.Collection.DependencyInjection;
using WoD.Sdk.Beta.Be.Scfd.Collection.Fetching;
using WoD.Sdk.Beta.Be.Scfd.Sources.Olx;
using WoD.Sdk.Beta.Be.Scfd.Sources.Olx.Constants;
using WoD.Sdk.Beta.Be.Scfd.Sources.Olx.DependencyInjection;
using WoD.Sdk.Beta.Be.ScfdAdapters.Afisha;
using WoD.Sdk.Beta.Be.ScfdAdapters.Module.Marketplace;
using WoD.Sdk.Beta.Be.ScfdAdapters.Module.Ocharo;
using WoD.Sdk.Beta.Be.ScfdAdapters.Olx;

namespace ScfdAdapters.Tests.Integration.Comparison;

/// <summary>Represents one source's two brokers: the engine's own and the collection package's typed one.</summary>
/// <param name="TargetKey">The planned target whose pipeline is compared.</param>
/// <param name="AdapterKey">The key of the engine adapter.</param>
/// <param name="AddToEngine">Registers the source in an SCFD host.</param>
/// <param name="AddBroker">Registers the typed broker, in an SCFD host or on its own.</param>
/// <param name="Broker">Resolves the typed broker.</param>
internal sealed record BrokerPair(
    string TargetKey,
    string AdapterKey,
    Action<IServiceCollection> AddToEngine,
    Action<SourceCollectionBuilder> AddBroker,
    Func<IServiceProvider, ISourceCollectionBroker> Broker)
{
    /// <summary>Gets OLX, whose typed broker the collection package ships.</summary>
    internal static BrokerPair Olx { get; } = new(OlxPipelinePlan.ApartmentsRent, OlxConstants.SourceKey,
        services => services.AddScfdListingContentSources(), builder => builder.AddOlxSourceCollectionBroker(),
        provider => provider.GetRequiredService<ISourceCollectionBroker<OlxGetAllRequest>>());

    /// <summary>Gets Afisha, whose typed broker is this comparison's own.</summary>
    internal static BrokerPair Afisha { get; } = new(AfishaPipelinePlan.Fashion, new AfishaSourceAdapter().Key,
        services => services.AddOcharoEventContentSources(), builder =>
        {
            builder.Services.TryAddSingleton<AfishaCaptureReader>();
            builder.AddSourceCollectionBroker<AfishaCollectionBroker>("afisha_website");
        },
        provider => provider.GetRequiredService<AfishaCollectionBroker>());

    /// <summary>Builds the typed broker as a product takes it: the collection package, with no engine and no store.</summary>
    /// <param name="origin">The origin its fetch reads.</param>
    internal ServiceProvider BuildAlone(RecordedOrigin origin)
    {
        var services = new ServiceCollection().AddSingleton<TimeProvider>(new SkippingClock()).AddSingleton<IFetchTransportFactory>(origin);
        AddBroker(services.AddSourceCollection());

        return services.BuildServiceProvider(validateScopes: true);
    }
}
