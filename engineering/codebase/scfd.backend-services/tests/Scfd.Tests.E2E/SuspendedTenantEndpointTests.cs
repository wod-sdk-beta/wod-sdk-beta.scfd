using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using AwesomeAssertions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Registration;
using WoD.Sdk.Beta.Be.Scfd.Tenants;

namespace Scfd.Tests.E2E;

/// <summary>A suspended tenant gets no new subscription over HTTP; no product code suspends one, so SQL does.</summary>
[Collection(ScfdApiCollection.Name)]
public sealed class SuspendedTenantEndpointTests(ScfdApiFixture fixture)
{
    [Fact]
    public async Task Subscribe_ShouldBeRefused_WhenTheTenantIsSuspended()
    {
        await using var scope = fixture.Host.Services.CreateAsyncScope();
        var tenant = (await scope.ServiceProvider.GetRequiredService<IRegistrationBroker>().RegisterTenantAsync(new TenantRegistration
        {
            Slug = "suspended-" + Guid.NewGuid().ToString("N")[..12], Name = "Suspended tenant fixture",
        })).ValueOrThrow();
        using var admin = fixture.CreateClient(ScfdApiFixture.OperatorKey);
        using var created = await admin.PostAsJsonAsync($"/api/tenants/{tenant.Id}/api-keys",
            new { name = "suspended", scopes = new[] { "subscriptions:manage" } });
        using var document = JsonDocument.Parse(await created.Content.ReadAsStringAsync());
        using var own = fixture.CreateClient(document.RootElement.GetProperty("data").GetProperty("secret").GetString()!);
        using var live = await own.GetAsync("/api/subscriptions");
        live.StatusCode.Should().Be(HttpStatusCode.OK, "the key works until the tenant is suspended");
        var configuration = fixture.Host.Services.GetRequiredService<IConfiguration>();
        await using (var connection = new NpgsqlConnection(configuration["DatabaseSettings:ConnectionString"]))
        {
            await connection.OpenAsync();
            await using var suspend = new NpgsqlCommand("UPDATE scfd.tenants SET status='suspended' WHERE id=@id", connection);
            suspend.Parameters.AddWithValue("id", tenant.Id);
            (await suspend.ExecuteNonQueryAsync()).Should().Be(1);
        }

        var declaration = new { tenantId = tenant.Id, name = "events", selector = new { domains = new[] { new { key = "sports" } } } };

        using var byOperator = await admin.PostAsJsonAsync("/api/subscriptions", declaration);
        using var byTenant = await own.PostAsJsonAsync("/api/subscriptions", declaration);

        byOperator.StatusCode.Should().Be(HttpStatusCode.NotFound, await byOperator.Content.ReadAsStringAsync());
        byTenant.StatusCode.Should().Be(HttpStatusCode.Unauthorized, "a suspended tenant's key is not live");
    }
}
