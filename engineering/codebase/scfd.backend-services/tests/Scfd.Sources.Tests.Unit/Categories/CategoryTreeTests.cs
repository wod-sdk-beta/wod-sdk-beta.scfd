using AwesomeAssertions;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.Categories;

namespace Scfd.Sources.Tests.Unit.Categories;

/// <summary>Pins the generic category tree and the key form: parent and depth come from the key, lookups keep load
/// order, and a load refuses nodes that do not form one whole tree.</summary>
public sealed class CategoryTreeTests
{
    [Fact]
    public void Load_ShouldDeriveParentAndDepthFromTheKey_AndKeepLoadOrder()
    {
        var tree = CategoryTree<InternalCategoryNode>.Load(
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
    public void Load_ShouldAcceptDepthSix_AndRefuseDepthSeven()
    {
        CategoryTree<InternalCategoryNode>.Load(Chain(6)).Nodes.Max(node => node.Depth)
            .Should().Be(CategoryKey.MaxDepth);

        var load = () => CategoryTree<InternalCategoryNode>.Load(Chain(7));

        load.Should().Throw<ArgumentException>().WithMessage("*depth 7*").Which.ParamName.Should().Be("nodes");
    }

    [Fact]
    public void Load_ShouldThrow_WhenAParentIsMissing()
    {
        var load = () => CategoryTree<InternalCategoryNode>.Load([Node("a"), Node("b/c")]);

        load.Should().Throw<ArgumentException>().WithMessage("*'b/c'*parent 'b'*");
    }

    [Fact]
    public void Load_ShouldThrow_WhenAKeyRepeats()
    {
        var load = () => CategoryTree<InternalCategoryNode>.Load([Node("a"), Node("a")]);

        load.Should().Throw<ArgumentException>().WithMessage("*key 'a' repeats*");
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("/a")]
    [InlineData("a/")]
    [InlineData("a//b")]
    public void Load_ShouldThrow_WhenAKeyIsBlankOrHasAnEmptySegment(string key)
    {
        var load = () => CategoryTree<InternalCategoryNode>.Load([Node("a"), Node(key)]);

        load.Should().Throw<ArgumentException>().WithMessage("*empty segment*");
    }

    [Theory]
    [InlineData("A")]
    [InlineData("a_b")]
    [InlineData("a--b")]
    [InlineData("a/b.c")]
    public void Load_ShouldThrow_WhenAKeySegmentIsNotLowercaseEnglishKebabCase(string key)
    {
        var load = () => CategoryTree<InternalCategoryNode>.Load([Node("a"), Node(key)]);

        load.Should().Throw<ArgumentException>().WithMessage($"*'{key}'*kebab-case*");
    }

    [Fact]
    public void CategoryKey_ShouldReadParentDepthAndAncestry()
    {
        CategoryKey.IsValid("real-estate/apartments-2").Should().BeTrue();
        CategoryKey.IsValid("Real-estate").Should().BeFalse();
        CategoryKey.IsValid(null).Should().BeFalse();
        CategoryKey.ParentOf("real-estate/apartments").Should().Be("real-estate");
        CategoryKey.ParentOf("real-estate").Should().BeNull();
        CategoryKey.DepthOf("real-estate/apartments/sale").Should().Be(3);
        CategoryKey.IsAtOrUnder("real-estate/apartments", "real-estate/apartments").Should().BeTrue();
        CategoryKey.IsAtOrUnder("real-estate/apartments/sale", "real-estate").Should().BeTrue();
        CategoryKey.IsAtOrUnder("real-estate-2", "real-estate").Should().BeFalse();
        CategoryKey.IsAtOrUnder("real-estate", "real-estate/apartments").Should().BeFalse();
    }

    private static InternalCategoryNode[] Chain(int depth)
    {
        return Enumerable.Range(1, depth)
            .Select(level => Node(string.Join('/', Enumerable.Range(1, level).Select(segment => $"s{segment}"))))
            .ToArray();
    }

    private static InternalCategoryNode Node(string key)
    {
        return CategoryFixture.Internal(key);
    }
}
