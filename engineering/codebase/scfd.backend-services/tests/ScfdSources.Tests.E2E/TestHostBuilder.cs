using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Scfd.Api.Configurations;
using WoD.Sdk.Beta.Be.Files.Testing.Fakes;

namespace ScfdSources.Tests.E2E;

/// <summary>Composes the deployed host for a test, on a test server and with fake Files.</summary>
internal static class TestHostBuilder
{
    /// <summary>Configures the host with its workers off; a later setting wins over an earlier one.</summary>
    /// <param name="settings">The test class's own settings, its database included.</param>
    /// <param name="more">Further settings of one test, or none.</param>
    internal static WebApplicationBuilder Compose(Dictionary<string, string?> settings, params IReadOnlyDictionary<string, string?>?[] more)
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            ApplicationName = typeof(Program).Assembly.GetName().Name,
            EnvironmentName = "Development",
        });
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Scfd:Operator:ApiKey"] = "hv_" + new string('t', 32),
            ["Scfd:Worker:Enabled"] = "false",
            ["AllowedHosts"] = "localhost",
            ["Logging:LogLevel:Default"] = "Warning",
        });
        foreach (var layer in more.Prepend(settings).OfType<IReadOnlyDictionary<string, string?>>())
            builder.Configuration.AddInMemoryCollection(layer);
        builder.WebHost.UseTestServer();
        builder.Configure();
        builder.Services.AddFakeFiles();

        return builder;
    }
}
