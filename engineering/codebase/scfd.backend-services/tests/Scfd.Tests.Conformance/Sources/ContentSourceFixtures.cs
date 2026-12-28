using WoD.Sdk.Beta.Be.Files.Testing.Fakes;
using WoD.Sdk.Beta.Be.Scfd.Testing.Registration;
using WoD.Sdk.Beta.Be.Scfd.Hosting.Configurations;
using Scfd.Tests.Conformance.Registration;
using Scfd.Tests.Shared;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Http;
using Microsoft.Extensions.Time.Testing;
using Scfd.Api;
using WoD.Sdk.Beta.Be.Scfd.Client;
using WoD.Sdk.Beta.Be.Scfd.Client.Delivery;
using WoD.Sdk.Beta.Be.Scfd.Client.Runs;
using WoD.Sdk.Beta.Be.Scfd.Client.Sources;
using WoD.Sdk.Beta.Be.Scfd.Module;
using WoD.Sdk.Beta.Be.Scfd.Module.Capabilities;
using WoD.Sdk.Beta.Be.Scfd.Module.Delivery;
using WoD.Sdk.Beta.Be.Scfd.Module.Engine;
using WoD.Sdk.Beta.Be.Scfd.Module.Extraction;
using WoD.Sdk.Beta.Be.Scfd.Module.Posts;
using WoD.Sdk.Beta.Be.Scfd.Module.Readers;
using WoD.Sdk.Beta.Be.Scfd.Module.Sources;
using WoD.Sdk.Beta.Be.Testing;

namespace Scfd.Tests.Conformance.Sources;

/// <summary>Form 1: the module with every broker the overview reads over, and no worker.</summary>
public sealed class ContentSourceModuleFixture : IAsyncLifetime
{
    public FakeTimeProvider Clock { get; } = new(new DateTimeOffset(2026, 11, 10, 9, 0, 0, TimeSpan.Zero));
    public ServiceProvider Services { get; private set; } = null!;
    public string ConnectionString { get; private set; } = null!;

    private TestDatabase database = null!;

    async Task IAsyncLifetime.InitializeAsync()
    {
        ConnectionString = database = (await PostgresServer.SharedAsync()).NewDatabase("source_conformance");
        var services = new ServiceCollection().AddLogging().AddSingleton<TimeProvider>(Clock);
        services.AddScfd().Configure(options => options.ConnectionString = ConnectionString);
        services.AddFakeFiles();
        services.AddScfdFetching();
        services.AddScfdReaders().BindEveryGenericReader().AddScfdExtraction().AddScfdPosts().AddScfdDelivery().AddScfdContentSources();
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

/// <summary>Forms 2 and 3: every HTTP broker against the service host, worker off, on the operator key.</summary>
public sealed class ContentSourceClientFixture : IAsyncLifetime
{
    private WebApiTestHost<Program> host = null!;
    private TestDatabase database = null!;

    /// <summary>Gets the declarations of the in-process host's code: no route registers a source.</summary>
    public IContentSourceDeclarer Declarer => new HostSourceDeclarer(host.Services);
    /// <summary>Gets the in-process host's own services.</summary>
    public IServiceProvider HostServices => host.Services;
    public TimeProvider Clock => host.Clock;
    public ServiceProvider Services { get; private set; } = null!;
    public string ConnectionString { get; private set; } = null!;

    async Task IAsyncLifetime.InitializeAsync()
    {
        database = (await PostgresServer.SharedAsync()).NewDatabase("source_client_conformance");
        string connectionString = ConnectionString = database;
        host = new WebApiTestHost<Program>
        {
            ConfigureConfigurationHook = configuration => configuration.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["DatabaseSettings:ConnectionString"] = connectionString,
                [HostConfiguration.OperatorApiKeySetting] = ServiceFixture.OperatorKey,
                ["Scfd:Worker:Enabled"] = "false",
                ["Logging:LogLevel:Default"] = "Warning",
            }),
            ConfigureServicesHook = own => own.AddFakeFiles().BindEveryGenericReader(),
        };
        var server = host.Server;
        var services = new ServiceCollection().AddLogging();
        services.AddScfdClient(options => { options.BaseAddress = server.BaseAddress; options.ApiKey = ServiceFixture.OperatorKey; });
        services.AddScfdRunClient();
        services.AddScfdDataClient();
        services.AddScfdContentSourceClient();
        services.ConfigureAll<HttpClientFactoryOptions>(options => options.HttpMessageHandlerBuilderActions.Add(builder => builder.PrimaryHandler = server.CreateHandler()));
        Services = services.BuildServiceProvider(validateScopes: true);
    }

    async Task IAsyncLifetime.DisposeAsync()
    {
        await Services.DisposeAsync();
        await host.DisposeAsync();
        await database.DisposeAsync();
    }
}
