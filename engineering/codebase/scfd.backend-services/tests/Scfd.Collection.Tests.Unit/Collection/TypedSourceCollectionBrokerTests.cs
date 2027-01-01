using AwesomeAssertions;
using Microsoft.Extensions.DependencyInjection;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Collection.Collection;
using WoD.Sdk.Beta.Be.Scfd.Collection.DependencyInjection;
using WoD.Sdk.Beta.Be.Scfd.Collection.Fetching;
using WoD.Sdk.Beta.Be.Scfd.Collection.Readers;
using WoD.Sdk.Beta.Be.Scfd.Collection.Testing;

namespace Scfd.Collection.Tests.Unit.Collection;

public sealed class TypedSourceCollectionBrokerTests
{
    private readonly FakePageFetcher _pages = new FakePageFetcher(SystemUtcClock.Instance).Page(TestRegistry.Catalog, $"item {TestRegistry.Ad("1")}");

    [Fact]
    public async Task AddSourceCollectionBroker_ShouldResolveTheTypedInterfaceToTheKeyedInstance()
    {
        var services = Services();
        services.AddSourceCollection().AddSourceCollectionBroker<TestTypedBroker>(TestRegistry.Key);
        await using var provider = Build(services);

        provider.GetRequiredService<ISourceCollectionBroker<TestGetAllRequest>>()
            .Should().BeSameAs(provider.GetRequiredKeyedService<ISourceCollectionBroker>(TestRegistry.Key));
    }

    [Fact]
    public void AddSourceCollectionBroker_ShouldRegisterNoTypedInterface_WhenTheBrokerImplementsNone()
    {
        var services = Services();
        services.AddSourceCollection().AddSourceCollectionBroker<TestStaticBroker>(TestRegistry.Key);

        services.Should().NotContain(service => service.ServiceType.IsGenericType
            && service.ServiceType.GetGenericTypeDefinition() == typeof(ISourceCollectionBroker<>));
    }

    [Fact]
    public async Task GetAll_ShouldReadThePage_WhenCalledThroughTheTypedInterface()
    {
        var services = Services();
        services.AddSourceCollection().AddSourceCollectionBroker<TestTypedBroker>(TestRegistry.Key);
        await using var provider = Build(services);
        var broker = provider.GetRequiredService<ISourceCollectionBroker<TestGetAllRequest>>();

        var result = await broker.GetAllAsync(new TestGetAllRequest { Url = TestRegistry.Catalog });

        var page = result.Should().BeOfType<Result<SourceCollectionPage>.Success>().Which.Value;
        page.Items.Should().ContainSingle().Which.Url.Should().Be(TestRegistry.Ad("1").AbsoluteUri);
        page.IsComplete.Should().BeTrue();
    }

    [Fact]
    public async Task AddSourceCollectionBroker_ShouldKeepTheFirstBrokerOfARequestType()
    {
        var services = Services();
        services.AddSourceCollection()
            .AddSourceCollectionBroker<TestTypedBroker>(TestRegistry.Key)
            .AddSourceCollectionBroker<LaterTypedBroker>(LaterTypedBroker.Key);
        await using var provider = Build(services);

        provider.GetServices<ISourceCollectionBroker<TestGetAllRequest>>()
            .Should().ContainSingle().Which.Should().BeSameAs(provider.GetRequiredKeyedService<ISourceCollectionBroker>(TestRegistry.Key));
        provider.GetRequiredKeyedService<ISourceCollectionBroker>(LaterTypedBroker.Key).Should().BeOfType<LaterTypedBroker>();
    }

    private ServiceCollection Services()
    {
        var services = new ServiceCollection();
        services.AddSingleton<IPageFetcher>(_pages);
        return services;
    }

    private static ServiceProvider Build(IServiceCollection services)
    {
        return services.BuildServiceProvider(
            new ServiceProviderOptions { ValidateOnBuild = true, ValidateScopes = true });
    }

    private sealed record TestGetAllRequest : SourceGetAllRequest;

    private class TestTypedBroker(StaticPageCollector collector)
        : StaticSourceCollectionBroker(collector), ISourceCollectionBroker<TestGetAllRequest>
    {
        public override string SourceKey => TestRegistry.Key;

        protected override IReadOnlyList<ICaptureReader> Readers { get; } = [new LineReader()];

        protected override IReadOnlyCollection<string> Hosts => TestRegistry.Hosts;

        public Task<Result<SourceCollectionPage>> GetAllAsync(TestGetAllRequest request, CancellationToken cancellationToken = default)
        {
            return base.GetAllAsync(request, cancellationToken);
        }
    }

    private sealed class LaterTypedBroker(StaticPageCollector collector) : TestTypedBroker(collector)
    {
        internal const string Key = "later_registry";

        public override string SourceKey => Key;
    }
}
