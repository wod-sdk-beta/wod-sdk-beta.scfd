using AwesomeAssertions;
using Microsoft.Extensions.Configuration;
using Scfd.Api.Configurations;

namespace Scfd.Tests.Unit.Configurations;

/// <summary>Holds the operator-facing keys of <c>Scfd:PipelineStages</c> to the members they bind.</summary>
public sealed class PipelineStageConfigurationTests
{
    [Fact]
    public void StageSeed_ShouldBindTheSourceKey_ToTheContentSource()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["Scfd:PipelineStages:0:Source"] = "www.olx.uz" })
            .Build();

        var seeds = configuration.GetSection("Scfd:PipelineStages").Get<PipelineStageConfiguration.StageSeed[]>();

        seeds.Should().ContainSingle().Which.ContentSource.Should().Be("www.olx.uz");
    }
}
