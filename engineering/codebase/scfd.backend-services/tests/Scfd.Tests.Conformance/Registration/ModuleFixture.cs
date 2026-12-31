using WoD.Sdk.Beta.Be.Files.Testing.Fakes;
using Scfd.Tests.Shared;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Enums;
using WoD.Sdk.Beta.Be.Scfd.Module;
using WoD.Sdk.Beta.Be.Scfd.Module.Readers;

namespace Scfd.Tests.Conformance.Registration;

/// <summary>Form 1: the module wired as a consumer wires it, over its own migrated PostgreSQL database.</summary>
public sealed class ModuleFixture : IAsyncLifetime
{
    /// <summary>Gets the clock the module stamps rows with.</summary>
    public FakeTimeProvider Clock { get; } = new(DateTimeOffset.UnixEpoch.AddDays(1));

    /// <summary>Gets the consumer's container.</summary>
    public ServiceProvider Services { get; private set; } = null!;

    /// <summary>Gets the database's connection string, for what only a scheduler writes.</summary>
    public string ConnectionString => _database;

    private TestDatabase _database = null!;

    async Task IAsyncLifetime.InitializeAsync()
    {
        _database = await ScfdTestDatabase.CreateMigratedAsync("conformance_module");
        var services = new ServiceCollection().AddLogging().AddSingleton<TimeProvider>(Clock);
        services.AddScfd().Configure(options => options.ConnectionString = _database);
        services.AddFakeFiles();
        services.BindGenericReaders(ContentSourceReadMethod.Sitemap);
        Services = services.BuildServiceProvider(validateScopes: true);
        await Services.MigrateScfdOnStartupAsync("test");
    }

    async Task IAsyncLifetime.DisposeAsync()
    {
        await Services.DisposeAsync();
        await _database.DisposeAsync();
    }
}
