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
using WoD.Sdk.Beta.Be.Scfd.Client.Delivery;
using WoD.Sdk.Beta.Be.Scfd.Client.Subjects;
using WoD.Sdk.Beta.Be.Testing;

namespace Scfd.Tests.Conformance.Subjects;

/// <summary>Forms 2 and 3: the client against the in-process service host, worker off; never a running image.</summary>
public sealed class SubjectClientFixture : IAsyncLifetime
{
    private WebApiTestHost<Program> _host = null!;
    private TestDatabase _database = null!;

    /// <summary>Gets the declarations of the in-process host's code: no route registers a source.</summary>
    public IContentSourceDeclarer Declarer => new HostSourceDeclarer(_host.Services);
    public TimeProvider Clock => _host.Clock;
    public ServiceProvider Services { get; private set; } = null!;
    public string ConnectionString { get; private set; } = null!;

    async Task IAsyncLifetime.InitializeAsync()
    {
        ConnectionString = _database = await ScfdTestDatabase.CreateMigratedAsync("subject_client_conformance");
        _host = new WebApiTestHost<Program>
        {
            ConfigureConfigurationHook = configuration => configuration.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["DatabaseSettings:ConnectionString"] = ConnectionString,
                [HostConfiguration.OperatorApiKeySetting] = ServiceFixture.OperatorKey,
                ["Scfd:Worker:Enabled"] = "false",
                ["Logging:LogLevel:Default"] = "Warning",
            }),
            ConfigureServicesHook = own => own.AddFakeFiles().BindEveryGenericReader(),
        };
        var server = _host.Server;
        var services = new ServiceCollection().AddLogging();
        services.AddScfdClient(options => { options.BaseAddress = server.BaseAddress; options.ApiKey = ServiceFixture.OperatorKey; });
        services.AddScfdDataClient().AddScfdSubjectClient();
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
