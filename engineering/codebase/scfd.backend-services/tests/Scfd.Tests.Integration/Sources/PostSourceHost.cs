using System.Text;
using Scfd.Tests.Shared;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using Npgsql;
using WoW.Two.Sdk.Beta.Be.Foundation.Results;
using WoW.Two.Sdk.Beta.Be.Scfd.Delivery;
using WoW.Two.Sdk.Beta.Be.Scfd.Extraction;
using WoW.Two.Sdk.Beta.Be.Scfd.Module;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.Delivery;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.Engine;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.Posts;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.Sources;
using WoW.Two.Sdk.Beta.Be.Scfd.Posts;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.Readers;
using WoW.Two.Sdk.Beta.Be.Scfd.Registration;
using WoW.Two.Sdk.Beta.Be.Scfd.Runs;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources;
using WoW.Two.Sdk.Beta.Be.Scfd.Tenants;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.Registration;

namespace Scfd.Tests.Integration.Sources;

/// <summary>The module with posts, delivery, the engine (no worker) and the Sources reads over a fresh database, a
/// tenant and the pool.</summary>
internal sealed class PostSourceHost(ServiceProvider services, AsyncServiceScope scope, string connectionString, FakeTimeProvider clock) : IAsyncDisposable
{
    internal FakeTimeProvider Clock { get; } = clock;
    internal IRegistrationBroker Registry => scope.ServiceProvider.GetRequiredService<IRegistrationBroker>();
    internal IPostPublisherDeclarations Publishers => scope.ServiceProvider.GetRequiredService<IPostPublisherDeclarations>();
    internal IPostBroker Posts => scope.ServiceProvider.GetRequiredService<IPostBroker>();
    internal IDeliveryBroker Delivery => scope.ServiceProvider.GetRequiredService<IDeliveryBroker>();
    internal IRunBroker Runs => scope.ServiceProvider.GetRequiredService<IRunBroker>();
    internal IPostSourceOverviewBroker Overview => scope.ServiceProvider.GetRequiredService<IPostSourceOverviewBroker>();
    internal Guid TenantId { get; private set; }

    internal static async Task<PostSourceHost> StartAsync(DateTimeOffset start)
    {
        var connectionString = (await PostgresServer.SharedAsync()).NewDatabase("sources");
        var clock = new FakeTimeProvider(start);
        var registration = new ServiceCollection().AddLogging().AddSingleton<TimeProvider>(clock);
        registration.AddScfd().Configure(options => options.ConnectionString = connectionString);
        registration.AddScfdPosts().AddScfdDelivery().AddScfdPostSources();
        registration.AddScfdEngine();
        var provider = registration.BuildServiceProvider(validateScopes: true);
        await provider.MigrateScfdOnStartupAsync("test");
        var host = new PostSourceHost(provider, provider.CreateAsyncScope(), connectionString, clock);
        host.TenantId = Value(await host.Registry.RegisterTenantAsync(new TenantRegistration { Slug = "ocharo", Name = "Ocharo" })).Id;

        return host;
    }

    internal async Task<int> ExecuteAsync(string sql, params (string Name, object Value)[] parameters)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        foreach (var (name, value) in parameters) command.Parameters.AddWithValue(name, value);

        return await command.ExecuteNonQueryAsync();
    }

    internal async Task<T> ScalarAsync<T>(string sql, params (string Name, object Value)[] parameters)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        foreach (var (name, value) in parameters) command.Parameters.AddWithValue(name, value);

        return (T)(await command.ExecuteScalarAsync())!;
    }

    internal Capture Capture(string handle, string key, string text) => new()
    {
        ExternalKey = key, Url = $"https://{handle}/{key}", RequestUrl = $"https://{handle}/{key}", FinalUrl = $"https://{handle}/{key}",
        CapturedAtUtc = Clock.GetUtcNow(), Body = Encoding.UTF8.GetBytes(text), ContentProjection = text, HttpStatus = 200, ContentType = "text/html",
    };

    internal static PostEnvelope Envelope(string title, string text) => new()
    {
        Kind = PostKind.Event, Title = title, Text = text, Language = new PostLanguage { Code = "ru" },
        Extraction = new ExtractionStamp { NormVersion = "test@1", RulesVersion = "test@1" },
    };

    internal static T Value<T>(Result<T> result) where T : notnull => result is Result<T>.Success success ? success.Value
        : throw new Xunit.Sdk.XunitException(((Result<T>.Failure)result).Error.Message);

    public async ValueTask DisposeAsync()
    {
        await scope.DisposeAsync();
        await services.DisposeAsync();
    }
}
