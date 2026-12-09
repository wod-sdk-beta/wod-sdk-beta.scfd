using System.Reflection;
using AwesomeAssertions;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostSourceCategories;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostSourceCategories.Enums;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.Olx;

namespace Scfd.Sources.Tests.Unit.Olx;

public sealed class OlxExternalCategoriesTests
{
    [Fact]
    public void Constants_ShouldBeExactlyTheNodesOfTheExternalTree()
    {
        var keys = Constants().Select(constant => constant.Key).ToList();

        keys.Should().OnlyHaveUniqueItems();
        keys.Should().BeEquivalentTo(OlxCategoryTrees.External.Nodes.Select(node => node.Key));
    }

    [Fact]
    public void Constants_ShouldNameTheOlxExternalLayer()
    {
        Constants().Should().NotBeEmpty().And.OnlyContain(
            constant => constant.Source == "olx_uz_website" && constant.LayerType == CategoryLayerType.External);
    }

    [Fact]
    public void Constants_ShouldNestAsTheTreeNests()
    {
        OlxExternalCategories.RealEstate.Apartments.Sale.Key.Should().Be("real-estate/apartments/sale");

        foreach (var parent in Constants())
            Children(parent).Should().OnlyContain(child => CategoryKey.ParentOf(child.Key) == parent.Key);
    }

    private static IEnumerable<OlxExternalCategory> Constants()
    {
        return typeof(OlxExternalCategories)
            .GetProperties(BindingFlags.Public | BindingFlags.Static)
            .SelectMany(property => SelfAndDescendants((OlxExternalCategory)property.GetValue(null)!));
    }

    private static IEnumerable<OlxExternalCategory> SelfAndDescendants(OlxExternalCategory constant)
    {
        return Children(constant).SelectMany(SelfAndDescendants).Prepend(constant);
    }

    // A node class declares its children alone, so every declared property must be a constant.
    private static IEnumerable<OlxExternalCategory> Children(OlxExternalCategory constant)
    {
        return constant.GetType()
            .GetProperties(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
            .Select(property => (OlxExternalCategory)property.GetValue(constant)!);
    }
}
