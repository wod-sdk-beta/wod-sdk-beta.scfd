using AwesomeAssertions;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.Scfd.Steps;

namespace Scfd.Tests.Unit.Sources;

/// <summary>The image hosts an adapter may declare: none by default; a declared set copies a post's images.</summary>
public sealed class ContentSourceMediaHostsTests
{
    [Fact]
    public void Descriptor_ShouldDeclareNoMediaHosts_UnlessTheAdapterDoes()
    {
        new AdapterDescriptor { Steps = [], Plans = new Dictionary<WorkType, IReadOnlyList<string>>() }.Media.Should().BeNull();
    }

    [Fact]
    public void Hosts_ShouldDefaultToTheWholeImageListAtATwoSecondGap()
    {
        var media = new ContentSourceMediaHosts { Domains = ["olxcdn.com"] };

        media.Limit.Should().Be(PostMediaCopyConstants.MaxImagesPerPost);
        media.MinDelay.Should().Be(TimeSpan.FromSeconds(2));
    }
}
