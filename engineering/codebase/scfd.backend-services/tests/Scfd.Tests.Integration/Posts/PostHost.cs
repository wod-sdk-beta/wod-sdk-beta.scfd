using WoD.Sdk.Beta.Be.Files.Testing.Fakes;
using WoD.Sdk.Beta.Be.Scfd.Testing.Registration;
using Scfd.Tests.Shared;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using Npgsql;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Delivery;
using WoD.Sdk.Beta.Be.Scfd.Module;
using WoD.Sdk.Beta.Be.Scfd.Module.Delivery;
using WoD.Sdk.Beta.Be.Scfd.Module.Posts;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.Scfd.Posts;
using WoD.Sdk.Beta.Be.Scfd.Registration;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.Scfd.Tenants;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Enums;

namespace Scfd.Tests.Integration.Posts;

internal sealed class PostHost(ServiceProvider services, AsyncServiceScope scope, TestDatabase database, FakeTimeProvider clock) : IAsyncDisposable
{
    internal string ConnectionString => database.ConnectionString;
    internal FakeTimeProvider Clock { get; } = clock;
    internal IPostBroker Posts => scope.ServiceProvider.GetRequiredService<IPostBroker>();
    internal IDeliveryBroker Delivery => scope.ServiceProvider.GetRequiredService<IDeliveryBroker>();
    internal IRegistrationBroker Registry => scope.ServiceProvider.GetRequiredService<IRegistrationBroker>();
    internal Guid TenantId { get; private set; }
    internal Guid ContentSourceId { get; private set; }
    internal Guid PipelineId { get; private set; }

    internal static async Task<PostHost> StartAsync(string? publisher = null)
    {
        var database = await ScfdTestDatabase.CreateMigratedAsync("posts");
        var clock = new FakeTimeProvider(new DateTimeOffset(2026, 10, 27, 9, 0, 0, TimeSpan.Zero));
        var provider = BuildServices(database, clock);
        await provider.MigrateScfdOnStartupAsync("test");
        var host = new PostHost(provider, provider.CreateAsyncScope(), database, clock);
        host.TenantId = Value(await host.Registry.RegisterTenantAsync(new TenantRegistration { Slug = "events", Name = "Events" })).Id;
        host.ContentSourceId = await host.ContentSourceAsync("mstar.uz", publisher);
        host.PipelineId = Value(await host.Registry.DeclarePipelineAsync(new PipelineDeclaration
        {
            ContentSourceId = host.ContentSourceId,
            Schedules = [new ScheduleDeclaration { Type = WorkType.Capture, ModeType = ScheduleModeType.Interval, Every = TimeSpan.FromHours(1) }, new ScheduleDeclaration { Type = WorkType.Check, ModeType = ScheduleModeType.Interval, Every = TimeSpan.FromHours(6) }],
        })).Id;

        return host;
    }

    /// <summary>Builds the services of a second host on this database, whose pool holds one connection.</summary>
    internal ServiceProvider BuildServicesOfOneConnection() =>
        BuildServices(new NpgsqlConnectionStringBuilder(ConnectionString) { MaxPoolSize = 1, Timeout = 2 }.ConnectionString, Clock);

    private static ServiceProvider BuildServices(string connectionString, TimeProvider clock)
    {
        var registration = new ServiceCollection().AddLogging().AddSingleton(clock);
        registration.AddScfd().Configure(options => options.ConnectionString = connectionString);
        registration.AddFakeFiles();
        registration.AddScfdPosts().AddScfdDelivery();

        return registration.BuildServiceProvider(validateScopes: true);
    }

    internal async Task<Guid> ContentSourceAsync(string handle, string? publisher = null) =>
        Value(await Registry.Declarer().DeclareContentSourceAsync(new ContentSourceRegistration
        {
            Spec = ContentSourceSpecs.Web(handle, ContentSourceReadMethod.Sitemap) with { ContentPublisherKey = await Registry.Declarer().PublisherKeyAsync(publisher ?? handle) },
        })).Id;

    internal async Task<T> ScalarAsync<T>(string sql, params (string Name, object Value)[] parameters)
    {
        await using var connection = new NpgsqlConnection(ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        foreach (var (name, value) in parameters) command.Parameters.AddWithValue(name, value);

        return (T)(await command.ExecuteScalarAsync())!;
    }

    internal Task<CursorPage<DeliveryEvent>> PullUntilAsync(Guid subscriptionId, Func<CursorPage<DeliveryEvent>, bool> ready, string? cursor = null, int limit = 100) =>
        Delivery.PullUntilAsync(subscriptionId, ready, cursor, limit);

    internal static T Value<T>(Result<T> result) where T : notnull => result is Result<T>.Success success ? success.Value
        : throw new Xunit.Sdk.XunitException(((Result<T>.Failure)result).Error.Message);

    public async ValueTask DisposeAsync()
    {
        await scope.DisposeAsync();
        await services.DisposeAsync();
        await database.DisposeAsync();
    }
}
