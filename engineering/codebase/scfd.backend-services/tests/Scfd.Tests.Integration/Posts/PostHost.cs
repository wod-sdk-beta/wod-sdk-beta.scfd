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
using WoD.Sdk.Beta.Be.Scfd.Module.Registration;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Enums;

namespace Scfd.Tests.Integration.Posts;

internal sealed class PostHost(ServiceProvider services, AsyncServiceScope scope, string connectionString, FakeTimeProvider clock) : IAsyncDisposable
{
    internal string ConnectionString { get; } = connectionString;
    internal FakeTimeProvider Clock { get; } = clock;
    internal IPostBroker Posts => scope.ServiceProvider.GetRequiredService<IPostBroker>();
    internal IDeliveryBroker Delivery => scope.ServiceProvider.GetRequiredService<IDeliveryBroker>();
    internal IRegistrationBroker Registry => scope.ServiceProvider.GetRequiredService<IRegistrationBroker>();
    internal IPostPublisherDeclarations Publishers => scope.ServiceProvider.GetRequiredService<IPostPublisherDeclarations>();
    internal Guid TenantId { get; private set; }
    internal Guid PostSourceId { get; private set; }
    internal Guid PipelineId { get; private set; }

    internal static async Task<PostHost> StartAsync(string? publisher = null)
    {
        var connectionString = (await PostgresServer.SharedAsync()).NewDatabase("posts");
        var clock = new FakeTimeProvider(new DateTimeOffset(2026, 10, 27, 9, 0, 0, TimeSpan.Zero));
        var registration = new ServiceCollection().AddLogging().AddSingleton<TimeProvider>(clock);
        registration.AddScfd().Configure(options => options.ConnectionString = connectionString);
        registration.AddFakeFiles();
        registration.AddScfdPosts().AddScfdDelivery();
        var provider = registration.BuildServiceProvider(validateScopes: true);
        await provider.MigrateScfdOnStartupAsync("test");
        var host = new PostHost(provider, provider.CreateAsyncScope(), connectionString, clock);
        host.TenantId = Value(await host.Registry.RegisterTenantAsync(new TenantRegistration { Slug = "events", Name = "Events" })).Id;
        host.PostSourceId = await host.PostSourceAsync("mstar.uz", publisher);
        host.PipelineId = Value(await host.Registry.DeclarePipelineAsync(new PipelineDeclaration
        {
            PostSourceId = host.PostSourceId,
            Schedules = [new ScheduleDeclaration { Type = WorkType.Capture, ModeType = ScheduleModeType.Interval, Every = TimeSpan.FromHours(1) }, new ScheduleDeclaration { Type = WorkType.Check, ModeType = ScheduleModeType.Interval, Every = TimeSpan.FromHours(6) }],
        })).Id;

        return host;
    }

    internal async Task<Guid> PostSourceAsync(string handle, string? publisher = null) =>
        Value(await Registry.Declarer().DeclarePostSourceAsync(new PostSourceRegistration
        {
            Spec = PostSourceSpecs.Web(handle, ContentSourceReadMethod.Sitemap) with { ContentPublisherKey = await Registry.Declarer().PublisherKeyAsync(publisher ?? handle) },
        })).Id;

    internal async Task<T> ScalarAsync<T>(string sql, params (string Name, object Value)[] parameters)
    {
        await using var connection = new NpgsqlConnection(ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        foreach (var (name, value) in parameters) command.Parameters.AddWithValue(name, value);

        return (T)(await command.ExecuteScalarAsync())!;
    }

    internal async Task<CursorPage<DeliveryEvent>> PullUntilAsync(Guid subscriptionId, Func<CursorPage<DeliveryEvent>, bool> ready, string? cursor = null, int limit = 100)
    {
        var elapsed = System.Diagnostics.Stopwatch.StartNew();
        while (true)
        {
            var page = Value(await Delivery.PullAsync(subscriptionId, cursor, limit));

            if (ready(page) || elapsed.Elapsed > TimeSpan.FromSeconds(5)) return page;

            await Task.Delay(50);
        }
    }

    internal static T Value<T>(Result<T> result) where T : notnull => result is Result<T>.Success success ? success.Value
        : throw new Xunit.Sdk.XunitException(((Result<T>.Failure)result).Error.Message);

    public async ValueTask DisposeAsync()
    {
        await scope.DisposeAsync();
        await services.DisposeAsync();
    }
}
