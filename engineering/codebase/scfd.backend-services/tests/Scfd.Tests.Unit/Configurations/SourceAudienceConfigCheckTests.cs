using AwesomeAssertions;
using Microsoft.Extensions.Configuration;
using Scfd.Api.Configurations;
using WoD.Sdk.Beta.Be.Files.Testing.Fakes;
using WoD.Sdk.Beta.Be.Meta;

namespace Scfd.Tests.Unit.Configurations;

/// <summary>Checks that <c>config check</c> answers an unknown source audience as a finding.</summary>
public sealed class SourceAudienceConfigCheckTests
{
    [Fact]
    public async Task ConfigCheck_ShouldReportTheSourceAudience_WhenItIsUnknown()
    {
        using var output = new StringWriter();
        using var error = new StringWriter();

        var exit = await ServiceHost.RunAsync(["config", "check"], builder =>
            {
                builder.Configuration.AddInMemoryCollection([new("Scfd:Sources:Audience", "pubic")]);
                builder.Configure();
                builder.Services.AddFakeFiles();
            },
            _ => throw new InvalidOperationException("A verb never serves."), null, output, error, CancellationToken.None);

        exit.Should().Be(1, output.ToString() + error);
        output.ToString().Should().Contain("config-result ").And.Contain("Scfd:Sources:Audience");
    }
}
