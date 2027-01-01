using WoD.Sdk.Beta.Be.Files.Testing.Fakes;
using System.Net;
using System.Text;
using AwesomeAssertions;
using Scfd.Tests.Shared;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.Routing.Patterns;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using WoD.Sdk.Beta.Be.Testing;
using RealEstateProgram = Scfd.RealEstate.Api.Program;

namespace Scfd.Tests.E2E;

/// <summary>Checks every endpoint both hosts map is authorized, and anonymous only where the allowlist says.</summary>
[Collection(ScfdApiCollection.Name)]
public sealed class EndpointAuthorizationTests(ScfdApiFixture fixture)
{
    private const string ApiHost = "Scfd.Api";
    private const string RealEstateHost = "Scfd.RealEstate.Api";
    private const string TestRoutes = "api/_test/";
    private const string Placeholder = "00000000-0000-0000-0000-000000000001";

    /// <summary>Holds the routes each host serves to a caller without a key on purpose.</summary>
    private static readonly Dictionary<string, string[]> Anonymous = new()
    {
        [ApiHost] = ["GET api/system/status", "GET api/console/access", "GET health"],
        [RealEstateHost] = ["GET health"],
    };

    /// <summary>Holds the SDK-default anonymous routes pending the security lane; add none without it.</summary>
    private static readonly Dictionary<string, string[]> AwaitingSecurity = new()
    {
        [ApiHost] = ["GET .well-known/{**slug}", "GET api/{**slug}", "GET openapi/{documentName}.json", "GET {*path:nonfile}"],
        [RealEstateHost] = ["GET openapi/{documentName}.json"],
    };

    [Theory]
    [InlineData(ApiHost)]
    [InlineData(RealEstateHost)]
    public async Task Endpoints_ShouldCarryAuthorizationMetadata_AndLetOnlyStatusConsoleAndHealthInAnonymously(string hostName)
    {
        await using var host = await HostAsync(hostName);
        var endpoints = Endpoints(host.Services);

        endpoints.Should().NotBeEmpty();
        endpoints.Where(endpoint => !endpoint.IsAuthorized && !endpoint.IsAnonymousAllowed).Select(endpoint => endpoint.Name)
            .Should().BeEmpty("every endpoint names its policy or allows anonymous callers on purpose");
        endpoints.Where(endpoint => endpoint.IsAnonymousAllowed || !endpoint.IsAuthorized).Select(endpoint => endpoint.Name)
            .Should().BeEquivalentTo(Anonymous[hostName].Concat(AwaitingSecurity[hostName]), "only these routes serve a caller without a key");
    }

    [Theory]
    [InlineData(ApiHost)]
    [InlineData(RealEstateHost)]
    public async Task Endpoints_ShouldAnswer401_WhenNoKeyIsSent(string hostName)
    {
        await using var host = await HostAsync(hostName);
        using var client = host.CreateClient();
        var answered = new List<string>();

        foreach (var endpoint in Endpoints(host.Services).Where(endpoint => !Anonymous[hostName].Contains(endpoint.Name) && !AwaitingSecurity[hostName].Contains(endpoint.Name)))
        {
            using var request = new HttpRequestMessage(new HttpMethod(endpoint.Method), endpoint.Path);
            if (endpoint.Method is "POST" or "PUT" or "PATCH")
                request.Content = new StringContent("{}", Encoding.UTF8, "application/json");
            using var response = await client.SendAsync(request);

            if (response.StatusCode != HttpStatusCode.Unauthorized)
                answered.Add($"{endpoint.Name} -> {(int)response.StatusCode}");
        }

        string.Join("; ", answered).Should().BeEmpty("a caller without a key gets nothing but 401");
    }

    /// <summary>Reads every route endpoint the host maps, minus probes, with its template filled in.</summary>
    private static IReadOnlyList<MappedEndpoint> Endpoints(IServiceProvider services)
    {
        return
        [
            .. services.GetRequiredService<EndpointDataSource>().Endpoints.OfType<RouteEndpoint>()
                .Where(endpoint => !Template(endpoint.RoutePattern).StartsWith(TestRoutes, StringComparison.Ordinal))
                .SelectMany(endpoint => (endpoint.Metadata.GetMetadata<IHttpMethodMetadata>()?.HttpMethods is { Count: > 0 } methods ? methods : ["GET"])
                    .Select(method => new MappedEndpoint(
                        $"{method} {Template(endpoint.RoutePattern)}",
                        method,
                        "/" + Fill(endpoint.RoutePattern),
                        endpoint.Metadata.GetOrderedMetadata<IAuthorizeData>().Count > 0 || endpoint.Metadata.GetMetadata<AuthorizationPolicy>() is not null,
                        endpoint.Metadata.GetMetadata<IAllowAnonymous>() is not null)))
                .OrderBy(endpoint => endpoint.Name, StringComparer.Ordinal),
        ];
    }

    private static string Template(RoutePattern pattern)
    {
        return (pattern.RawText ?? string.Empty).TrimStart('/');
    }

    /// <summary>Fills each route parameter: a Guid, a number for a numeric constraint, else a plain segment.</summary>
    private static string Fill(RoutePattern pattern)
    {
        return string.Join('/', pattern.PathSegments.Select(segment => string.Concat(segment.Parts.Select(part => part switch
        {
            RoutePatternLiteralPart literal => literal.Content,
            RoutePatternSeparatorPart separator => separator.Content,
            RoutePatternParameterPart parameter => Value(parameter),
            _ => string.Empty,
        }))));
    }

    private static string Value(RoutePatternParameterPart parameter)
    {
        var constraints = parameter.ParameterPolicies.Select(policy => policy.Content ?? policy.ParameterPolicy?.GetType().Name ?? string.Empty).ToArray();

        if (constraints.Any(constraint => constraint.Contains("guid", StringComparison.OrdinalIgnoreCase))) return Placeholder;
        if (constraints.Any(constraint => constraint.Contains("int", StringComparison.OrdinalIgnoreCase) || constraint.Contains("long", StringComparison.OrdinalIgnoreCase))) return "1";
        if (constraints.Any(constraint => constraint.Contains("bool", StringComparison.OrdinalIgnoreCase))) return "true";

        return "probe";
    }

    /// <summary>Uses the shared deployed host, or boots the real-estate host over its own migrated database.</summary>
    private async Task<BootedHost> HostAsync(string hostName)
    {
        if (hostName == ApiHost) return new BootedHost(() => fixture.Host.CreateClient(), fixture.Host.Services, null, null);

        var database = await ScfdTestDatabase.CreateMigratedAsync("estate_access");
        var realEstate = new WebApiTestHost<RealEstateProgram>
        {
            ConfigureConfigurationHook = configuration => configuration.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["DatabaseSettings:ConnectionString"] = database,
                ["Scfd:Operator:ApiKey"] = ScfdApiFixture.OperatorKey,
                ["AllowedHosts"] = "localhost",
                ["Logging:LogLevel:Default"] = "Warning",
            }),
            ConfigureServicesHook = fakeFiles => fakeFiles.AddFakeFiles(),
        };
        // Building a client starts the host, which checks the migration set and maps its routes.
        using var client = realEstate.CreateClient();

        return new BootedHost(() => realEstate.CreateClient(), realEstate.Services, realEstate, database);
    }

    /// <summary>One route and method a host maps: its allowlist name, filled path and metadata.</summary>
    private sealed record MappedEndpoint(
        string Name,
        string Method,
        string Path,
        bool IsAuthorized,
        bool IsAnonymousAllowed);

    /// <summary>A booted host under test; it disposes the host and its database only when the test booted it.</summary>
    private sealed record BootedHost(
        Func<HttpClient> CreateClient,
        IServiceProvider Services,
        IAsyncDisposable? Owned,
        TestDatabase? Database) : IAsyncDisposable
    {
        public async ValueTask DisposeAsync()
        {
            if (Owned is not null)
                await Owned.DisposeAsync();
            if (Database is not null)
                await Database.DisposeAsync();
        }
    }
}
