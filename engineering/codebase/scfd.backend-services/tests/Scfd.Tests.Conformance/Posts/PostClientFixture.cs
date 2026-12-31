using WoD.Sdk.Beta.Be.Eca.ContentPackages.Models;
using WoD.Sdk.Beta.Be.Files.Testing.Fakes;
using WoD.Sdk.Beta.Be.Scfd.Testing.Registration;
using WoD.Sdk.Beta.Be.Scfd.Hosting.Configurations;
using Scfd.Tests.Conformance.Registration;
using Scfd.Tests.Conformance.Skipping;
using Scfd.Tests.Shared;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Http;
using Scfd.Api;
using WoD.Sdk.Beta.Be.Scfd.Client;
using WoD.Sdk.Beta.Be.Scfd.Client.Delivery;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.Scfd.Steps;
using WoD.Sdk.Beta.Be.Scfd.Testing.Delivery;
using WoD.Sdk.Beta.Be.Testing;

namespace Scfd.Tests.Conformance.Posts;

public sealed class PostClientFixture : IAsyncLifetime
{
    private WebApiTestHost<Program>? _host;
    private TestDatabase? _database;
    public TimeProvider Clock => _host?.Clock ?? TimeProvider.System;
    public ServiceProvider Services { get; private set; } = null!;
    public string ConnectionString { get; private set; } = null!;

    /// <summary>Gets the in-process host's declarations; a running host has none, so a seeding case skips.</summary>
    public IContentSourceDeclarer Declarer => _host is { } inProcess
        ? new HostSourceDeclarer(inProcess.Services)
        : throw new ImageRunSkipException();

    /// <summary>Gets the in-process host's services, for a step no route offers; a running host has none.</summary>
    public IServiceProvider HostServices => _host?.Services ?? throw new ImageRunSkipException();
    async Task IAsyncLifetime.InitializeAsync()
    {
        string? key = Environment.GetEnvironmentVariable(ServiceFixture.ApiKeyVariable);
        if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable(ServiceFixture.BaseUrlVariable)))
        {
            key = ServiceFixture.OperatorKey;
            _database = await ScfdTestDatabase.CreateMigratedAsync("post_client_conformance");
            var connectionString = ConnectionString = _database;
            _host = new WebApiTestHost<Program>
            {
                ConfigureConfigurationHook = configuration => configuration.AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["DatabaseSettings:ConnectionString"] = connectionString,
                    [HostConfiguration.OperatorApiKeySetting] = ServiceFixture.OperatorKey,
                    ["Scfd:Worker:Enabled"] = "false",
                    ["Logging:LogLevel:Default"] = "Warning",
                }),
                ConfigureServicesHook = services =>
                {
                    services.AddFakeFiles();
                    services.AddSingleton(PostDeliveryBrokerConformance.TagQuietFilter);
                    // The startup sync would store the OLX and Afisha sources, which the source directory case does not expect.
                    services.RemoveAll<ContentPackageDeclaration>().RemoveAll<PipelinePlanDeclaration>().RemoveAll<SourceReaderBinding>().BindEveryGenericReader();
                    // A suite sends more from its one address than the host's per-IP limit lets through in a minute.
                    services.PostConfigure<RateLimiterOptions>(limiter => limiter.GlobalLimiter = null);
                },
            };
        }
        Services = BuildClient(key);
    }

    /// <summary>Builds the client's services under a key, over the in-process host or the running one.</summary>
    /// <param name="apiKey">The operator's key or a tenant's.</param>
    public ServiceProvider BuildClient(string? apiKey)
    {
        var services = new ServiceCollection().AddLogging();
        var address = _host?.Server.BaseAddress ?? new Uri(Environment.GetEnvironmentVariable(ServiceFixture.BaseUrlVariable)!);
        services.AddScfdClient(options => { options.BaseAddress = address; options.ApiKey = apiKey; });
        if (_host?.Server is { } server)
            services.ConfigureAll<HttpClientFactoryOptions>(options => options.HttpMessageHandlerBuilderActions.Add(builder => builder.PrimaryHandler = server.CreateHandler()));
        services.AddScfdDataClient();

        return services.BuildServiceProvider(validateScopes: true);
    }
    async Task IAsyncLifetime.DisposeAsync()
    {
        await Services.DisposeAsync();
        if (_host is not null) await _host.DisposeAsync();
        if (_database is not null) await _database.DisposeAsync();
    }
}
