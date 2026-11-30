using AwesomeAssertions;
using WoW.Two.Sdk.Beta.Be.Harvest.Sources;

namespace Harvest.Tests.Unit.Sources;

/// <summary>Pins the generic category tree: parent and depth come from the key, lookups keep load order, and
/// <see cref="SourceCategoryTree.Load"/> refuses nodes that do not form one whole tree.</summary>
public sealed class SourceCategoryTreeTests
{
    private static readonly Uri BaseUrl = new("https://www.olx.uz");

    [Fact]
    public void Load_ShouldDeriveParentAndDepthFromTheKey_AndKeepLoadOrder()
    {
        var tree = SourceCategoryTree.Load(BaseUrl,
            [Node("a/b", "2"), Node("a", "1"), Node("c", "4"), Node("a/b/d", "3"), Node("a/e", "5")]);

        tree.Top.Select(node => node.Key).Should().Equal("a", "c");
        tree.ChildrenOf("a").Select(node => node.Key).Should().Equal("a/b", "a/e");
        tree.ChildrenOf("a/b/d").Should().BeEmpty();
        tree.ChildrenOf("missing").Should().BeEmpty();
        tree.TryFind("a/b/d", out var leaf).Should().BeTrue();
        leaf!.ParentKey.Should().Be("a/b");
        leaf.Depth.Should().Be(3);
        tree.TryFind("a", out var top).Should().BeTrue();
        top!.ParentKey.Should().BeNull();
        top.Depth.Should().Be(1);
        tree.TryFind("a/x", out _).Should().BeFalse();
    }

    [Fact]
    public void Load_ShouldAcceptDepthSix()
    {
        var tree = SourceCategoryTree.Load(BaseUrl, Chain(6));

        tree.Nodes.Max(node => node.Depth).Should().Be(SourceCategoryTree.MaxDepth);
    }

    [Fact]
    public void Load_ShouldThrow_WhenAParentIsMissing()
    {
        var load = () => SourceCategoryTree.Load(BaseUrl, [Node("a", "1"), Node("b/c", "2")]);

        load.Should().Throw<ArgumentException>().WithMessage("*'b/c'*parent 'b'*");
    }

    [Fact]
    public void Load_ShouldThrow_WhenAKeyRepeats()
    {
        var load = () => SourceCategoryTree.Load(BaseUrl, [Node("a", "1"), Node("a", "2")]);

        load.Should().Throw<ArgumentException>().WithMessage("*key 'a' repeats*");
    }

    [Fact]
    public void Load_ShouldThrow_WhenANativeIdRepeats()
    {
        var load = () => SourceCategoryTree.Load(BaseUrl, [Node("a", "1"), Node("b", "1")]);

        load.Should().Throw<ArgumentException>().WithMessage("*native id '1'*'b'*");
    }

    [Fact]
    public void Load_ShouldThrow_WhenANodeSitsDeeperThanSix()
    {
        var load = () => SourceCategoryTree.Load(BaseUrl, Chain(7));

        load.Should().Throw<ArgumentException>().WithMessage("*depth 7*");
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("/a")]
    [InlineData("a/")]
    [InlineData("a//b")]
    public void Load_ShouldThrow_WhenAKeyIsBlankOrHasAnEmptySegment(string key)
    {
        var load = () => SourceCategoryTree.Load(BaseUrl, [Node("a", "1"), Node(key, "2")]);

        load.Should().Throw<ArgumentException>().WithMessage("*empty segment*");
    }

    [Theory]
    [InlineData("a_b")]
    [InlineData("a/b_c")]
    [InlineData("A")]
    [InlineData("a/B")]
    [InlineData("-a")]
    [InlineData("a-")]
    [InlineData("a--b")]
    [InlineData("a b")]
    [InlineData("a.b")]
    [InlineData("kvartiry_\u00e4")]
    public void Load_ShouldThrow_WhenAKeySegmentIsNotLowercaseEnglishKebabCase(string key)
    {
        var load = () => SourceCategoryTree.Load(BaseUrl, [Node("a", "1"), Node(key, "2")]);

        load.Should().Throw<ArgumentException>().WithMessage($"*'{key}'*kebab-case*");
    }

    [Fact]
    public void Load_ShouldAcceptKebabSegmentsWithDigits_AndKeepTheRouteAsGiven()
    {
        var node = Node("real-estate/apartments-2", "2") with { Route = "/nedvizhimost/kvartiry_2/" };

        var tree = SourceCategoryTree.Load(BaseUrl, [Node("real-estate", "1"), node]);

        tree.TryFind("real-estate/apartments-2", out var found).Should().BeTrue();
        found!.Route.Should().Be("/nedvizhimost/kvartiry_2/");
        found.ParentKey.Should().Be("real-estate");
    }

    [Fact]
    public void Load_ShouldThrow_WhenTheBaseUrlIsRelative()
    {
        var load = () => SourceCategoryTree.Load(new Uri("/olx", UriKind.Relative), [Node("a", "1")]);

        load.Should().Throw<ArgumentException>().WithMessage("*not absolute*");
    }

    private static SourceCategoryNode[] Chain(int depth)
    {
        return Enumerable.Range(1, depth)
            .Select(level => Node(string.Join('/', Enumerable.Range(1, level).Select(segment => $"s{segment}")), $"{level}"))
            .ToArray();
    }

    private static SourceCategoryNode Node(string key, string nativeId)
    {
        return new SourceCategoryNode
        {
            Key = key,
            NativeId = nativeId,
            Labels = new Dictionary<string, string> { ["uz"] = key, ["ru"] = key },
            Route = $"/{key}/",
            InPicker = true,
        };
    }
}
