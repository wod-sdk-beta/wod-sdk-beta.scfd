using WoD.Sdk.Beta.Be.Files.Testing.Fakes;
using Scfd.Tests.Shared;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using WoD.Sdk.Beta.Be.Scfd.Module;
using WoD.Sdk.Beta.Be.Scfd.Module.Capabilities;
using WoD.Sdk.Beta.Be.Scfd.Module.Delivery;
using WoD.Sdk.Beta.Be.Scfd.Module.Engine;
using WoD.Sdk.Beta.Be.Scfd.Module.Extraction;
using WoD.Sdk.Beta.Be.Scfd.Module.Posts;
using WoD.Sdk.Beta.Be.Scfd.Module.Readers;

namespace Scfd.Tests.Conformance.Runs;

public sealed class RunModuleFixture : IAsyncLifetime
{
    public FakeTimeProvider Clock { get; } = new(new DateTimeOffset(2026, 10, 27, 9, 0, 0, TimeSpan.Zero));
    public ServiceProvider Services { get; private set; } = null!;
    /// <summary>Gets the fixture database, where the history cases seed runs.</summary>
    public string ConnectionString { get; private set; } = null!;

    private TestDatabase database = null!;

    async Task IAsyncLifetime.InitializeAsync()
    {
        database = (await PostgresServer.SharedAsync()).NewDatabase("run_conformance");
        string connectionString = ConnectionString = database;
        var services = new ServiceCollection().AddLogging().AddSingleton<TimeProvider>(Clock);
        services.AddScfd().Configure(options => options.ConnectionString = connectionString);
        services.AddFakeFiles();
        services.AddScfdFetching();
        services.AddScfdReaders().BindEveryGenericReader().AddScfdExtraction().AddScfdPosts().AddScfdDelivery();
        services.AddScfdEngine();
        Services = services.BuildServiceProvider(validateScopes: true);
        await Services.MigrateScfdOnStartupAsync("test");
    }

    async Task IAsyncLifetime.DisposeAsync()
    {
        await Services.DisposeAsync();
        await database.DisposeAsync();
    }
}
