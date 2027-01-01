using WoD.Sdk.Beta.Be.Files.Testing.Fakes;
using AwesomeAssertions;
using Scfd.Api.Configurations;
using Scfd.Api.Sources;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using WoD.Sdk.Beta.Be.Meta;

namespace ScfdSources.Tests.E2E;

public sealed class ContentSourcesVerbTests
{
    [Theory]
    [InlineData("")]
    [InlineData("processing")]
    [InlineData("processing --list")]
    public async Task Sources_ShouldAnswerItsUsageWithoutServing_WhenTheCommandIsUnknown(string commandLine)
    {
        using var output = new StringWriter();
        using var error = new StringWriter();
        int exit = await ServiceHost.RunAsync(["sources", .. commandLine.Split(' ', StringSplitOptions.RemoveEmptyEntries)],
            builder =>
            {
                builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["DB_CONNECTION"] = "Host=127.0.0.1;Port=1;Database=unreachable;Username=synthetic;Timeout=1",
                });
                builder.Configure();
                builder.Services.AddFakeFiles();
                builder.Services.AddEveryRegisteredSource(builder.Configuration);
            },
            _ => throw new InvalidOperationException("A verb must not start the source host."),
            verbs => verbs.AddHostVerb(ContentSourcesVerb.Name, (services, verb, ct) =>
                ContentSourcesVerb.RunAsync(services, verb.Arguments, verb.Output, verb.Error, ct)),
            output, error, CancellationToken.None);

        exit.Should().Be(2, error.ToString());
        error.ToString().Should().Contain("Usage: sources catalog");
        output.ToString().Should().BeEmpty();
    }
}
