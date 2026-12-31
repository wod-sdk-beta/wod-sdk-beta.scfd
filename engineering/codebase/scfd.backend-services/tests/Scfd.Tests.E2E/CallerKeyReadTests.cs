using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Json;
using System.Reflection;
using System.Text.Json;
using AwesomeAssertions;
using Microsoft.Extensions.DependencyInjection;
using Scfd.Tests.Shared;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Module.Registration;
using WoD.Sdk.Beta.Be.Scfd.Registration;
using WoD.Sdk.Beta.Be.Scfd.Tenants;

namespace Scfd.Tests.E2E;

/// <summary>Counts the store reads of a tenant key over HTTP.</summary>
public sealed class CallerKeyReadTests
{
    [Fact]
    public async Task Request_ShouldReadTheCallersKeyOnce_AndReadItAgainOnTheNextRequest()
    {
        var reads = new ConcurrentQueue<string>();
        await using var database = await ScfdTestDatabase.CreateMigratedAsync("caller_reads");
        await using var host = ScfdApiFixture.CreateHost(database, services: collection => collection.AddScoped(
            provider => KeyReadCounter.Over(ActivatorUtilities.CreateInstance<ModuleRegistrationBroker>(provider), reads)));
        using var admin = host.CreateClient();
        admin.DefaultRequestHeaders.Add("X-Api-Key", ScfdApiFixture.OperatorKey);
        await using var scope = host.Services.CreateAsyncScope();
        var tenant = (await scope.ServiceProvider.GetRequiredService<IRegistrationBroker>().RegisterTenantAsync(
            new TenantRegistration { Slug = "key-reads", Name = "Key reads fixture" })).ValueOrThrow();
        using var created = await admin.PostAsJsonAsync($"/api/tenants/{tenant.Id}/api-keys",
            new { name = "reads", scopes = new[] { "subscriptions:manage" } });
        using var document = JsonDocument.Parse(await created.Content.ReadAsStringAsync());
        using var own = host.CreateClient();
        own.DefaultRequestHeaders.Add("X-Api-Key", document.RootElement.GetProperty("data").GetProperty("secret").GetString());
        reads.Clear();

        using var first = await own.GetAsync("/api/subscriptions");

        first.StatusCode.Should().Be(HttpStatusCode.OK, await first.Content.ReadAsStringAsync());
        reads.Should().ContainSingle("authorization and the controller share one read");

        using var second = await own.GetAsync("/api/subscriptions");

        second.StatusCode.Should().Be(HttpStatusCode.OK);
        reads.Should().HaveCount(2, "nothing is kept beyond the request");
    }

    /// <summary>Passes every call on and notes each key read.</summary>
    public class KeyReadCounter : DispatchProxy
    {
        private IRegistrationBroker _inner = null!;
        private ConcurrentQueue<string> _reads = null!;

        internal static IRegistrationBroker Over(IRegistrationBroker inner, ConcurrentQueue<string> reads)
        {
            var proxy = Create<IRegistrationBroker, KeyReadCounter>();
            var counter = (KeyReadCounter)(object)proxy;
            (counter._inner, counter._reads) = (inner, reads);
            return proxy;
        }

        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args)
        {
            if (targetMethod!.Name == nameof(IRegistrationBroker.GetApiKeyAsync))
                _reads.Enqueue(targetMethod.Name);
            return targetMethod.Invoke(_inner, args);
        }
    }
}
