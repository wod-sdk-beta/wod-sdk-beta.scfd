using WoD.Sdk.Beta.Be.Files.Testing.Fakes;
using WoD.Sdk.Beta.Be.Scfd.Testing.Registration;
using WoD.Sdk.Beta.Be.Scfd.Hosting.Configurations;
using Scfd.Tests.Conformance.Registration;
using Scfd.Tests.Shared;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Http;
using Scfd.Api;
using WoD.Sdk.Beta.Be.Scfd.Client;
using WoD.Sdk.Beta.Be.Scfd.Client.Runs;
using WoD.Sdk.Beta.Be.Testing;

namespace Scfd.Tests.Conformance.Runs;

/// <summary>Uses the service routes in process with the worker off, so queue controls never fetch sources.</summary>
public sealed class RunClientFixture : IAsyncLifetime
{
    private WebApiTestHost<Program> _host = null!;
    private TestDatabase _database = null!;

    /// <summary>Gets the declarations of the in-process host's code: no route registers a source.</summary>
    public IContentSourceDeclarer Declarer => new HostSourceDeclarer(_host.Services);
    /// <summary>Gets the in-process host's container.</summary>
    public IServiceProvider HostServices => _host.Services;
    public ServiceProvider Services { get; private set; } = null!;
    /// <summary>Gets the service's database, where the history cases seed runs.</summary>
    public string ConnectionString { get; private set; } = null!;

    async Task IAsyncLifetime.InitializeAsync()
    {
        _database = await ScfdTestDatabase.CreateMigratedAsync("run_client_conformance");
        string connectionString = ConnectionString = _database;
        _host = new WebApiTestHost<Program>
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
        var server = _host.Server;
        var services = new ServiceCollection().AddLogging();
        services.AddScfdClient(options => { options.BaseAddress = server.BaseAddress; options.ApiKey = ServiceFixture.OperatorKey; });
        services.AddScfdRunClient();
        services.ConfigureAll<HttpClientFactoryOptions>(options => options.HttpMessageHandlerBuilderActions.Add(builder => builder.PrimaryHandler = server.CreateHandler()));
        Services = services.BuildServiceProvider(validateScopes: true);
    }

    async Task IAsyncLifetime.DisposeAsync()
    {
        await Services.DisposeAsync();
        await _host.DisposeAsync();
        await _database.DisposeAsync();
    }
}
