using AwesomeAssertions;
using WoW.Two.Sdk.Beta.Be.Scfd.Pipelines;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostSources.Constants;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources;
using WoW.Two.Sdk.Beta.Be.Scfd.Steps;

namespace Scfd.Tests.Unit.Sources;

/// <summary>The image hosts an adapter may declare: none by default, and a declared set copies a post's whole image list
/// at the two second gap unless the adapter narrows it.</summary>
public sealed class PostSourceMediaHostsTests
{
    [Fact]
    public void Descriptor_ShouldDeclareNoMediaHosts_UnlessTheAdapterDoes()
    {
        new AdapterDescriptor { Steps = [], Plans = new Dictionary<WorkType, IReadOnlyList<string>>() }.Media.Should().BeNull();
    }

    [Fact]
    public void Hosts_ShouldDefaultToTheWholeImageListAtATwoSecondGap()
    {
        var media = new PostSourceMediaHosts { Domains = ["olxcdn.com"] };

        media.Limit.Should().Be(PostSourceConstants.MaxPostImages);
        media.MinDelay.Should().Be(TimeSpan.FromSeconds(2));
    }
}
