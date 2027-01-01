using AwesomeAssertions;
using WoD.Sdk.Beta.Be.Scfd.Module.Subjects;
using WoD.Sdk.Beta.Be.ScfdAdapters.Module.Marketplace;

namespace Scfd.Tests.Unit.Configurations;

/// <summary>Checks that the deploy descriptor names what a target has to set and what rebuilds the image.</summary>
public sealed class DeployDescriptorTests
{
    [Theory]
    [InlineData(RentalTermsOptions.SectionName + ":" + nameof(RentalTermsOptions.Models) + ":0")]
    [InlineData(RentalTermsOptions.SectionName + ":" + nameof(RentalTermsOptions.Models) + ":1")]
    [InlineData(SubjectConstants.SectionName + ":MatchModel")]
    public void Settings_ShouldDeclareTheModelRoute(string key)
    {
        Lines().Should().Contain(line => line.StartsWith(key + ":", StringComparison.Ordinal));
    }

    [Fact]
    public void Paths_ShouldRebuildTheImage_WhenTheDockerignoreChanges()
    {
        Lines().Should().Contain("- codebase/.dockerignore");
    }

    private static string[] Lines()
    {
        for (var folder = new DirectoryInfo(AppContext.BaseDirectory); folder is not null; folder = folder.Parent)
        {
            var path = Path.Combine(folder.FullName, "engineering", "deployment", "deploy.yml");

            if (File.Exists(path))
                return [.. File.ReadLines(path).Select(line => line.Trim())];
        }

        throw new FileNotFoundException("engineering/deployment/deploy.yml was not found above the test output.");
    }
}
