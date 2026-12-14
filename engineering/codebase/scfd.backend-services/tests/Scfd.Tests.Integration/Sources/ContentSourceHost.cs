using WoD.Sdk.Beta.Be.Files.Testing.Fakes;
using System.Text;
using Scfd.Tests.Shared;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using Npgsql;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Delivery;
using WoD.Sdk.Beta.Be.Scfd.Extraction;
using WoD.Sdk.Beta.Be.Scfd.Module;
using WoD.Sdk.Beta.Be.Scfd.Module.Delivery;
using WoD.Sdk.Beta.Be.Scfd.Module.Engine;
using WoD.Sdk.Beta.Be.Scfd.Module.Posts;
using WoD.Sdk.Beta.Be.Scfd.Module.Sources;
using WoD.Sdk.Beta.Be.Scfd.Posts;
using WoD.Sdk.Beta.Be.Scfd.Collection.Readers;
using WoD.Sdk.Beta.Be.Scfd.Registration;
using WoD.Sdk.Beta.Be.Scfd.Runs;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.Scfd.Tenants;
using WoD.Sdk.Beta.Be.Scfd.Module.Registration;

namespace Scfd.Tests.Integration.Sources;

/// <summary>Module with posts, delivery, the engine (no worker) and the Sources reads over a fresh database.</summary>
internal sealed class ContentSourceHost(ServiceProvider services, AsyncServiceScope scope, string connectionString, FakeTimeProvider clock) : IAsyncDisposable
{
    internal FakeTimeProvider Clock { get; } = clock;
    internal IServiceProvider Services => services;
    internal IRegistrationBroker Registry => scope.ServiceProvider.GetRequiredService<IRegistrationBroker>();
    internal IContentPublisherDeclarations Publishers => scope.ServiceProvider.GetRequiredService<IContentPublisherDeclarations>();
    internal IPostBroker Posts => scope.ServiceProvider.GetRequiredService<IPostBroker>();
    internal IDeliveryBroker Delivery => scope.ServiceProvider.GetRequiredService<IDeliveryBroker>();
    internal IRunBroker Runs => scope.ServiceProvider.GetRequiredService<IRunBroker>();
    internal IContentSourceOverviewBroker Overview => scope.ServiceProvider.GetRequiredService<IContentSourceOverviewBroker>();
    internal Guid TenantId { get; private set; }

    internal static async Task<ContentSourceHost> StartAsync(DateTimeOffset start)
    {
        var connectionString = await ScfdTestDatabase.CreateMigratedAsync("sources");
        var clock = new FakeTimeProvider(start);
        var registration = new ServiceCollection().AddLogging().AddSingleton<TimeProvider>(clock);
        registration.AddScfd().Configure(options => options.ConnectionString = connectionString);
        registration.AddFakeFiles();
        registration.AddScfdPosts().AddScfdDelivery().AddScfdContentSources();
        registration.AddScfdEngine();
        var provider = registration.BuildServiceProvider(validateScopes: true);
        await provider.MigrateScfdOnStartupAsync("test");
        var host = new ContentSourceHost(provider, provider.CreateAsyncScope(), connectionString, clock);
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
        Type = PostType.Event, Title = title, Text = text, Language = new PostLanguage { Code = "ru" },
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
