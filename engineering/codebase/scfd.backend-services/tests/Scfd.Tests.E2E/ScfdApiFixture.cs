using WoD.Sdk.Beta.Be.Files.Testing.Fakes;
using System.Net.Http.Headers;
using Microsoft.AspNetCore.RateLimiting;
using WoD.Sdk.Beta.Be.Scfd.Hosting.Configurations;
using WoD.Sdk.Beta.Be.Scfd.Module.Search;
using Scfd.Tests.Shared;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Scfd.Api;
using WoD.Sdk.Beta.Be.Identity.ApiKeys;
using WoD.Sdk.Beta.Be.Testing;

namespace Scfd.Tests.E2E;

/// <summary>Boots the real API — its store boot, self-test and migrations — over a fresh PostgreSQL database.</summary>
public sealed class ScfdApiFixture : IAsyncLifetime
{
    private TestDatabase _database = null!;

    /// <summary>Holds the public host the target allows beside <c>localhost</c>, like <c>AllowedHosts</c>.</summary>
    public const string PublicHost = "harvest.example.test";

    /// <summary>Holds the operator key the host is configured with — a test value, never a deployed one.</summary>
    public const string OperatorKey = "hv_EndToEndOperatorKey0000000000000";

    /// <summary>Holds the first reading of the shared host's fake clock, which its captures carry.</summary>
    public static readonly DateTimeOffset StartsAt = DateTimeOffset.UtcNow;

    /// <summary>Gets the booted API host.</summary>
    public WebApiTestHost<Program> Host { get; private set; } = null!;

    /// <summary>Declares a site source under a publisher named after its handle and returns its id.</summary>
    /// <param name="handle">The source's host name.</param>
    public async Task<string> DeclareContentSourceAsync(string handle)
    {
        var source = await new HostSourceDeclarer(Host.Services).DeclareSiteAsync(handle);

        return source.Id.ToString();
    }

    /// <summary>Creates a client that sends <paramref name="apiKey"/>, or no key when null.</summary>
    /// <param name="apiKey">The key to send in <c>X-Api-Key</c>.</param>
    public HttpClient CreateClient(string? apiKey = null)
    {
        var client = Host.CreateClient();
        if (apiKey is not null)
            client.DefaultRequestHeaders.Add(ApiKeyAuthenticationDefaults.HeaderName, apiKey);
        client.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        return client;
    }

    /// <summary>Creates a host over <paramref name="connectionString"/> with the test target's settings.</summary>
    /// <param name="connectionString">The database.</param>
    /// <param name="settings">Further settings over the test target's, such as the shared AI switch.</param>
    /// <param name="services">Further registrations after the host's, such as a scripted model caller.</param>
    /// <param name="startAt">The fake clock's first reading, set before the host starts.</param>
    public static WebApiTestHost<Program> CreateHost(
        string connectionString,
        IReadOnlyDictionary<string, string?>? settings = null,
        Action<IServiceCollection>? services = null,
        DateTimeOffset? startAt = null)
    {
        var host = new WebApiTestHost<Program>
        {
            ConfigureConfigurationHook = configuration => configuration.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["DatabaseSettings:ConnectionString"] = connectionString,
                [HostConfiguration.OperatorApiKeySetting] = OperatorKey,
                ["AllowedHosts"] = PublicHost + ";localhost",
                ["Logging:LogLevel:Default"] = "Warning",
                ["Scfd:Worker:Enabled"] = "false",
            }),
            ConfigureHostHook = settings is null ? null
                : builder => builder.ConfigureHostConfiguration(configuration => configuration.AddInMemoryCollection(settings)),
            ConfigureServicesHook = collection =>
            {
                collection.AddFakeFiles().BindEveryGenericReader();
                // The whole run calls one host from one address, more often than the 600 requests a minute a caller may make.
                collection.PostConfigure<RateLimiterOptions>(limits => limits.GlobalLimiter = null);
                collection.AddControllers().AddApplicationPart(typeof(PostSearchEngineProbeController).Assembly);
                collection.AddOptions<PostSearchOptions>().BindConfiguration(PostSearchOptions.SectionName);
                services?.Invoke(collection);
            },
        };

        // A started host holds periodic timers, and a later jump from 2000 would replay every tick.
        if (startAt is { } start)
            host.Clock.SetUtcNow(start);

        return host;
    }

    async Task IAsyncLifetime.InitializeAsync()
    {
        // Stays empty, unlike the other fixtures' clones of the template: it proves the real host's first start.
        _database = (await PostgresServer.SharedAsync()).NewDatabase("e2e");
        Host = CreateHost(_database, startAt: StartsAt);

        // Building a client starts the host, which creates the database, checks it and applies the migration set.
        using var client = Host.CreateClient();
    }

    async Task IAsyncLifetime.DisposeAsync()
    {
        await Host.DisposeAsync();
        await _database.DisposeAsync();
    }
}

/// <summary>Shares one <see cref="ScfdApiFixture"/> across the whole E2E run.</summary>
[CollectionDefinition(Name)]
public sealed class ScfdApiCollection : ICollectionFixture<ScfdApiFixture>
{
    /// <summary>Holds the name of the shared E2E collection.</summary>
    public const string Name = "harvest-api";
}
