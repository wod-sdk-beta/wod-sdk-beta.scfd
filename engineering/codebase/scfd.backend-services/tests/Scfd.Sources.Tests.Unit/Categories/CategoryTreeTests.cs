using AwesomeAssertions;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostSourceCategories;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostSourceCategories.Models;

namespace Scfd.Sources.Tests.Unit.Categories;

/// <summary>Pins the generic category tree and the key helpers: parent and depth come from the key, and lookups keep load
/// order. What makes a tree whole is the validator's, not the tree's.</summary>
public sealed class CategoryTreeTests
{
    [Fact]
    public void Load_ShouldDeriveParentAndDepthFromTheKey_AndKeepLoadOrder()
    {
        var tree = CategoryTree<InternalCategorySpec>.Load(
            [Node("a/b"), Node("a"), Node("c"), Node("a/b/d"), Node("a/e")]);

        tree.Nodes.Select(node => node.Key).Should().Equal("a/b", "a", "c", "a/b/d", "a/e");
        tree.Top.Select(node => node.Key).Should().Equal("a", "c");
        tree.ChildrenOf("a").Select(node => node.Key).Should().Equal("a/b", "a/e");
        tree.ChildrenOf("a/b/d").Should().BeEmpty();
        tree.ChildrenOf("missing").Should().BeEmpty();
        tree.TryFind("a/b/d", out var leaf).Should().BeTrue();
        leaf!.ParentKey.Should().Be("a/b");
        leaf.Depth.Should().Be(3);
        tree.TryFind("a/x", out _).Should().BeFalse();
    }

    [Fact]
    public void CategoryKey_ShouldReadParentDepthAndAncestry()
    {
        CategoryKey.ParentOf("real-estate/apartments").Should().Be("real-estate");
        CategoryKey.ParentOf("real-estate").Should().BeNull();
        CategoryKey.DepthOf("real-estate/apartments/sale").Should().Be(3);
        CategoryKey.IsAtOrUnder("real-estate/apartments", "real-estate/apartments").Should().BeTrue();
        CategoryKey.IsAtOrUnder("real-estate/apartments/sale", "real-estate").Should().BeTrue();
        CategoryKey.IsAtOrUnder("real-estate-2", "real-estate").Should().BeFalse();
        CategoryKey.IsAtOrUnder("real-estate", "real-estate/apartments").Should().BeFalse();
        CategoryKey.NearestAtOrAbove("real-estate/apartments/sale", key => key == "real-estate").Should().Be("real-estate");
        CategoryKey.NearestAtOrAbove("real-estate/apartments/sale", key => key.Length > 30).Should().BeNull();
    }

    private static InternalCategorySpec Node(string key)
    {
        return CategoryFixture.Internal(key);
    }
}
