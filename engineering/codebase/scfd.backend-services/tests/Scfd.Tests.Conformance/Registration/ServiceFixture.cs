using WoD.Sdk.Beta.Be.Files.Testing.Fakes;
using WoD.Sdk.Beta.Be.Scfd.Testing.Registration;
using WoD.Sdk.Beta.Be.Scfd.Hosting.Configurations;
using Scfd.Tests.Conformance.Skipping;
using Scfd.Tests.Shared;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Scfd.Api;
using WoD.Sdk.Beta.Be.Scfd.Client;
using WoD.Sdk.Beta.Be.Testing;

namespace Scfd.Tests.Conformance.Registration;

/// <summary>Forms 2 and 3: the client wired as a consumer wires it, against the service host.</summary>
/// <remarks>Set <c>CONFORMANCE_BASE_URL</c> and <c>CONFORMANCE_API_KEY</c> to target a running host or image.</remarks>
public sealed class ServiceFixture : IAsyncLifetime
{
    /// <summary>Holds the variable that points the suite at a running host or image.</summary>
    public const string BaseUrlVariable = "CONFORMANCE_BASE_URL";

    /// <summary>Holds the variable that carries the running host's operator key.</summary>
    public const string ApiKeyVariable = "CONFORMANCE_API_KEY";

    /// <summary>Holds the operator key the in-process host is configured with, a test value.</summary>
    public const string OperatorKey = "hv_ConformanceOperatorKey0000000000";

    private readonly Uri? _runningHost = Environment.GetEnvironmentVariable(BaseUrlVariable) is { Length: > 0 } url ? new Uri(url) : null;
    private WebApiTestHost<Program>? _host;
    private TestDatabase? _database;

    /// <summary>Gets the clock the service stamps rows with.</summary>
    public TimeProvider Clock => _host?.Clock ?? TimeProvider.System;

    /// <summary>Gets the in-process host's connection string; a running host has none, so a seeding case skips.</summary>
    public string ConnectionString => _database is { } inProcess ? inProcess : throw new ImageRunSkipException();

    /// <summary>Gets the consumer's container.</summary>
    public ServiceProvider Services { get; private set; } = null!;

    /// <summary>Gets the in-process host's declarations; a running host has none, so a seeding case skips.</summary>
    public IContentSourceDeclarer Declarer => _host is { } inProcess
        ? new HostSourceDeclarer(inProcess.Services)
        : throw new ImageRunSkipException();

    async Task IAsyncLifetime.InitializeAsync()
    {
        var services = new ServiceCollection().AddLogging();
        if (_runningHost is not null)
        {
            var key = Environment.GetEnvironmentVariable(ApiKeyVariable);
            services.AddScfdClient(options =>
            {
                options.BaseAddress = _runningHost;
                options.ApiKey = key;
            });
        }
        else
        {
            _database = await ScfdTestDatabase.CreateMigratedAsync("conformance_service");
            _host = new WebApiTestHost<Program>
            {
                ConfigureConfigurationHook = configuration => configuration.AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["DatabaseSettings:ConnectionString"] = _database,
                    [HostConfiguration.OperatorApiKeySetting] = OperatorKey,
                    ["Scfd:Worker:Enabled"] = "false",
                    ["Logging:LogLevel:Default"] = "Warning",
                }),
                ConfigureServicesHook = own => own.AddFakeFiles().BindEveryGenericReader(),
            };
            var testServer = _host.Server;
            services.AddScfdClient(options =>
                {
                    options.BaseAddress = testServer.BaseAddress;
                    options.ApiKey = OperatorKey;
                })
                .ConfigurePrimaryHttpMessageHandler(testServer.CreateHandler);
        }

        Services = services.BuildServiceProvider(validateScopes: true);
    }

    async Task IAsyncLifetime.DisposeAsync()
    {
        await Services.DisposeAsync();
        if (_host is not null)
            await _host.DisposeAsync();
        if (_database is not null)
            await _database.DisposeAsync();
    }
}
