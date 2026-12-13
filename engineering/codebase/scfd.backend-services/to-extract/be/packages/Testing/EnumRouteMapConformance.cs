using WoD.Sdk.Beta.Be.Foundation.Enums;
using Xunit;

namespace WoD.Sdk.Beta.Be.Testing.Enums;

/// <summary>Provides the conformance suite of a routed, append-only source enum mapped onto a tree target enum.</summary>
/// <typeparam name="TSource">The source enum, marked <c>[AppendOnly]</c>, whose members carry routes.</typeparam>
/// <typeparam name="TTarget">The target tree enum, whose members carry <see cref="MapsFromAttribute"/>.</typeparam>
/// <remarks>Described in <c>to-extract/be/packages/Testing/README.md</c>.</remarks>
public abstract class EnumRouteMapConformance<TSource, TTarget> : AppendOnlyEnumConformance<TSource>
    where TSource : struct, Enum
    where TTarget : struct, Enum
{
    /// <summary>Gets the route pattern the source enum must declare.</summary>
    protected abstract string RoutePattern { get; }

    /// <summary>Gets the constant that holds the route pattern, for the message.</summary>
    protected abstract string RoutePatternName { get; }

    /// <summary>Gets the most levels the target tree may have.</summary>
    protected abstract int MaxTargetLevels { get; }

    /// <summary>Gets the words the messages name the sides and their members by.</summary>
    protected abstract EnumMapWording Wording { get; }

    /// <summary>Gets the attributes only source members carry.</summary>
    protected abstract IReadOnlyList<Type> SourceAttributes { get; }

    /// <summary>Gets the attributes only target members carry.</summary>
    protected abstract IReadOnlyList<Type> TargetAttributes { get; }

    /// <summary>Every source member declares a route.</summary>
    [Fact]
    public void SourceRoutes_ShouldBeDeclaredOnEveryMember()
    {
        EnumCheck.Holds("SourceRouteDeclared", EnumRouteChecks.RoutesDeclared<TSource>($"{Wording.Source} {Wording.Member}"));
    }

    /// <summary>The source enum declares a route pattern that is a regular expression.</summary>
    [Fact]
    public void SourceRoutePattern_ShouldBeDeclared()
    {
        EnumCheck.Holds("SourceRoutePatternDeclared", EnumRouteChecks.PatternDeclared<TSource>());
    }

    /// <summary>The source enum's route pattern is the expected one.</summary>
    [Fact]
    public void SourceRoutePattern_ShouldBeTheExpectedFormat()
    {
        EnumCheck.Holds("SourceRoutePatternExpected", EnumRouteChecks.PatternIs<TSource>(RoutePattern, RoutePatternName, $"{Wording.Source} {Wording.Member}"));
    }

    /// <summary>Every source route matches its enum's pattern.</summary>
    [Fact]
    public void SourceRoutes_ShouldMatchThePattern()
    {
        EnumCheck.Holds("SourceRouteCanonical", EnumRouteChecks.RoutesMatchPattern<TSource>());
    }

    /// <summary>No two source members declare the same route.</summary>
    [Fact]
    public void SourceRoutes_ShouldBeUnique()
    {
        EnumCheck.Holds("SourceRouteUnique", EnumRouteChecks.RoutesUnique<TSource>());
    }

    /// <summary>Every source member declares its English name.</summary>
    [Fact]
    public void SourceDisplayNames_ShouldBeDeclared()
    {
        EnumCheck.Holds("SourceDisplayNameDeclared", EnumDisplayNameChecks.Declared<TSource>());
    }

    /// <summary>Every target member declares its English name.</summary>
    [Fact]
    public void TargetDisplayNames_ShouldBeDeclared()
    {
        EnumCheck.Holds("TargetDisplayNameDeclared", EnumDisplayNameChecks.Declared<TTarget>());
    }

    /// <summary>Every target parent is a defined member, never the member itself, on a chain that ends at a root.</summary>
    [Fact]
    public void TargetParents_ShouldBeValid()
    {
        EnumCheck.Holds("TargetParentValid", EnumTreeChecks.ParentsValid<TTarget>());
    }

    /// <summary>The target tree is at most <see cref="MaxTargetLevels"/> levels deep.</summary>
    [Fact]
    public void TargetTree_ShouldStayWithinItsLevels()
    {
        EnumCheck.Holds("TargetDepth", EnumTreeChecks.DepthAtMost<TTarget>(MaxTargetLevels, Wording.Target));
    }

    /// <summary>Every mapped source is a defined member, named once, by one target.</summary>
    [Fact]
    public void Mappings_ShouldNameEachSourceOnce()
    {
        EnumCheck.Holds("MappingSourceOnce", EnumMapChecks.SourcesMappedOnce<TSource, TTarget>());
    }

    /// <summary>Every target leaf maps one source or more and no parent maps any.</summary>
    [Fact]
    public void Mappings_ShouldSitOnLeavesOnly()
    {
        EnumCheck.Holds("MappingLeafOnly", EnumMapChecks.MappedOnLeavesOnly<TSource, TTarget>(Wording));
    }

    /// <summary>No mapped source nests under another mapped one.</summary>
    [Fact]
    public void Mappings_ShouldNotNestOneMappedSourceUnderAnother()
    {
        EnumCheck.Holds("MappingSourceNotNested", EnumRouteMapChecks.MappedSourcesNotNested<TSource, TTarget>());
    }

    /// <summary>Every live source leaf sits under one live mapped route, so collection walks it.</summary>
    [Fact]
    public void Mappings_ShouldCollectEveryLiveSourceLeaf()
    {
        EnumCheck.Holds("MappingSourceLeafCollected", EnumRouteMapChecks.LiveSourceLeavesCollected<TSource, TTarget>(Wording));
    }

    /// <summary>Every source leaf, live or retired, resolves to a target, so its stored rows classify.</summary>
    [Fact]
    public void Mappings_ShouldClassifyEverySourceLeaf()
    {
        EnumCheck.Holds("MappingSourceLeafClassified", EnumRouteMapChecks.SourceLeavesClassified<TSource, TTarget>(Wording));
    }

    /// <summary>No source member carries a target attribute.</summary>
    [Fact]
    public void SourceMembers_ShouldCarryNoTargetAttributes()
    {
        EnumCheck.Holds("SourceAttributePlaced", EnumMemberChecks.AttributesAbsent<TSource>(Wording.Source, TargetAttributes));
    }

    /// <summary>No target member carries a source attribute.</summary>
    [Fact]
    public void TargetMembers_ShouldCarryNoSourceAttributes()
    {
        EnumCheck.Holds("TargetAttributePlaced", EnumMemberChecks.AttributesAbsent<TTarget>(Wording.Target, SourceAttributes));
    }

    /// <summary>No two members of either enum share a value.</summary>
    [Fact]
    public void Members_ShouldHaveValuesOfTheirOwn()
    {
        EnumCheck.Holds("MemberValueDistinct", [.. EnumMemberChecks.ValuesDistinct<TSource>(), .. EnumMemberChecks.ValuesDistinct<TTarget>()]);
    }

    /// <summary>No two members of either enum share a snake_case name, the key a store writes.</summary>
    [Fact]
    public void Members_ShouldHaveSnakeCaseNamesOfTheirOwn()
    {
        EnumCheck.Holds("MemberSnakeCaseNameDistinct", [.. EnumMemberChecks.SnakeCaseNamesDistinct<TSource>(), .. EnumMemberChecks.SnakeCaseNamesDistinct<TTarget>()]);
    }
}
