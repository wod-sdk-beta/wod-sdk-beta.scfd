using AwesomeAssertions;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostSourceCategories.Validators;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.Olx;

namespace Scfd.Sources.Tests.Unit.Olx;

/// <summary>Pins OLX.uz's embedded category data: a registry validates its real declaration data, so the runtime tree
/// trusts it.</summary>
public sealed class OlxCategoryTreesTests
{
    [Fact]
    public void ExternalSpec_ShouldPassTheTreeValidator()
    {
        var result = new ExternalCategoryTreeSpecValidator().Validate(OlxCategoryTrees.ExternalSpec);

        result.Errors.Select(error => $"{error.PropertyName}: {error.ErrorMessage}").Take(10).Should().BeEmpty();
        result.IsValid.Should().BeTrue();
    }

    [Fact]
    public void ExternalSpec_ShouldBelongToTheOlxWebsiteSource()
    {
        OlxCategoryTrees.ExternalSpec.PostSourceKey.Should().Be("olx_uz_website");
        OlxCategoryTrees.External.PostSourceKey.Should().Be("olx_uz_website");
        OlxCategoryTrees.External.Nodes.Should().HaveCount(OlxCategoryTrees.ExternalSpec.Categories.Count);
    }
}
